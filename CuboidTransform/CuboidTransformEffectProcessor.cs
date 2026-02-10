using CuboidTransform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;
using Vortice.Mathematics;
using Vortice.WIC;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;

namespace CuboidTransform
{
    internal class CuboidTransformEffectProcessor : IVideoEffectProcessor, IDisposable
    {
        private readonly CuboidTransformEffect item;
        private readonly IGraphicsDevicesAndContext devices;
        private ID2D1Image? input;
        private DisposeCollector disposer = new DisposeCollector();
        private ID2D1CommandList? commandList;
        private readonly FaceEffectChain[] faceChains;

        // WICファクトリを一度だけ生成
        private readonly IWICImagingFactory wicFactory = new IWICImagingFactory();
        // 画像キャッシュ
        private readonly Dictionary<string, ID2D1Bitmap> bitmapCache = new();

        private static readonly Matrix5x4 Matrix5x4Identity = new Matrix5x4 { M11 = 1f, M22 = 1f, M33 = 1f, M44 = 1f };

        public ID2D1Image Output => commandList ?? (input ?? throw new InvalidOperationException("Input is null"));

        public CuboidTransformEffectProcessor(IGraphicsDevicesAndContext devices, CuboidTransformEffect item)
        {
            this.devices = devices;
            this.item = item;
            faceChains = new FaceEffectChain[6];
            for (int i = 0; i < 6; i++)
            {
                faceChains[i] = new FaceEffectChain(devices.DeviceContext);
            }
        }

        private ID2D1Image GetFaceImage(string path, ID2D1Image fallback)
        {
            if (!item.UseIndividualFaces || string.IsNullOrEmpty(path)) return fallback;

            if (bitmapCache.TryGetValue(path, out var bitmap)) return bitmap;

            if (File.Exists(path))
            {
                try
                {
                    using var decoder = wicFactory.CreateDecoderFromFileName(path);
                    using var frame = decoder.GetFrame(0);
                    using var converter = wicFactory.CreateFormatConverter();
                    converter.Initialize(frame, Vortice.WIC.PixelFormat.Format32bppPBGRA);

                    var newBitmap = devices.DeviceContext.CreateBitmapFromWicBitmap(converter);
                    bitmapCache[path] = newBitmap;
                    return newBitmap;
                }
                catch { return fallback; }
            }
            return fallback;
        }

        public DrawDescription Update(EffectDescription effectDescription)
        {
            var frame = effectDescription.ItemPosition.Frame;
            var length = effectDescription.ItemDuration.Frame;
            var fps = effectDescription.FPS;
            var dc = devices.DeviceContext;

            float mainImgW = 1, mainImgH = 1;
            if (input != null)
            {
                var b = dc.GetImageLocalBounds(input);
                mainImgW = b.Right - b.Left;
                mainImgH = b.Bottom - b.Top;
            }

            float w = (item.SizeMode == SizeMode.AutoSize) ? mainImgW : (float)item.Width.GetValue(frame, length, fps);
            float h = (item.SizeMode == SizeMode.AutoSize) ? mainImgH : (float)item.Height.GetValue(frame, length, fps);
            float d = (float)item.Depth.GetValue(frame, length, fps);

            var drawDesc = effectDescription.DrawDescription;

            float d2r = (float)Math.PI / 180.0f;
            Matrix4x4 localRotation = Matrix4x4.CreateRotationZ(drawDesc.Rotation.Z * d2r) *
                                       Matrix4x4.CreateRotationY(drawDesc.Rotation.Y * d2r) *
                                       Matrix4x4.CreateRotationX(drawDesc.Rotation.X * d2r);

            Matrix4x4 worldTranslation = Matrix4x4.CreateTranslation(drawDesc.Draw.X, drawDesc.Draw.Y, drawDesc.Draw.Z);
            Matrix4x4 perspective = new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, -0.001f, 0, 0, 0, 1);
            Matrix4x4 m_fullProjection = localRotation * worldTranslation * drawDesc.Camera * perspective;

            Vector4 projectedCenter = Vector4.Transform(Vector3.Zero, m_fullProjection);
            float tx = 0, ty = 0, tz = 0;
            if (Math.Abs(projectedCenter.W) > 1e-6f)
            {
                tx = projectedCenter.X / projectedCenter.W;
                ty = projectedCenter.Y / projectedCenter.W;
                tz = projectedCenter.W;
            }

            Matrix4x4 m_adjustment = Matrix4x4.CreateTranslation(-tx, -ty, 0);
            Matrix4x4 m_internalDraw = m_fullProjection * m_adjustment;

            if (!Matrix4x4.Invert(drawDesc.Camera, out Matrix4x4 invView)) invView = Matrix4x4.Identity;
            Vector3 worldEye = Vector3.Transform(new Vector3(0, 0, 1000), invView);
            Vector3 eyeRelative = worldEye - new Vector3(drawDesc.Draw.X, drawDesc.Draw.Y, drawDesc.Draw.Z);
            if (!Matrix4x4.Invert(localRotation, out Matrix4x4 invRot)) invRot = Matrix4x4.Identity;
            Vector3 localEye = Vector3.Transform(eyeRelative, invRot);

            disposer.RemoveAndDispose(ref commandList);
            commandList = dc.CreateCommandList();
            dc.Target = commandList;
            dc.BeginDraw();
            dc.Clear(null);

            if (input != null && w > 0 && h > 0 && d > 0 && projectedCenter.W > 0)
            {
                const float gapFix = 1.0f;
                var faces = new List<CubeFace>();
                if (item.ShowFront) faces.Add(new CubeFace(w + gapFix, h + gapFix, Matrix4x4.CreateTranslation(0, 0, d / 2), new Vector3(0, 0, 1), localEye, item.FrontPath));
                if (item.ShowBack) faces.Add(new CubeFace(w + gapFix, h + gapFix, Matrix4x4.CreateRotationY((float)Math.PI) * Matrix4x4.CreateTranslation(0, 0, -d / 2), new Vector3(0, 0, -1), localEye, item.BackPath));
                if (item.ShowRight) faces.Add(new CubeFace(d + gapFix, h + gapFix, Matrix4x4.CreateRotationY((float)Math.PI / 2) * Matrix4x4.CreateTranslation(w / 2, 0, 0), new Vector3(1, 0, 0), localEye, item.RightPath));
                if (item.ShowLeft) faces.Add(new CubeFace(d + gapFix, h + gapFix, Matrix4x4.CreateRotationY(-(float)Math.PI / 2) * Matrix4x4.CreateTranslation(-w / 2, 0, 0), new Vector3(-1, 0, 0), localEye, item.LeftPath));
                if (item.ShowTop) faces.Add(new CubeFace(w + gapFix, d + gapFix, Matrix4x4.CreateRotationX(-(float)Math.PI / 2) * Matrix4x4.CreateTranslation(0, -h / 2, 0), new Vector3(0, -1, 0), localEye, item.TopPath));
                if (item.ShowBottom) faces.Add(new CubeFace(w + gapFix, d + gapFix, Matrix4x4.CreateRotationX((float)Math.PI / 2) * Matrix4x4.CreateTranslation(0, h / 2, 0), new Vector3(0, 1, 0), localEye, item.BottomPath));

                faces.Sort((a, b) => b.SortKey.CompareTo(a.SortKey));

                for (int i = 0; i < faces.Count; i++)
                {
                    var face = faces[i];
                    var chain = faceChains[i];
                    ID2D1Image faceImg = GetFaceImage(face.Path, input);
                    var faceBounds = dc.GetImageLocalBounds(faceImg);
                    float faceW = faceBounds.Right - faceBounds.Left;
                    float faceH = faceBounds.Bottom - faceBounds.Top;
                    Vector2 faceCenter = new Vector2((faceBounds.Left + faceBounds.Right) / 2.0f, (faceBounds.Top + faceBounds.Bottom) / 2.0f);
                    Matrix4x4 faceOriginReset = Matrix4x4.CreateTranslation(-faceCenter.X, -faceCenter.Y, 0);

                    chain.SetInput(faceImg);

                    var scaleMode = (item.InterpolationMode == InterpolationModeType.NearestNeighbor) ? ScaleInterpolationMode.NearestNeighbor : ScaleInterpolationMode.Linear;
                    var transMode = (item.InterpolationMode == InterpolationModeType.NearestNeighbor) ? Transform3DInterpolationMode.NearestNeighbor : Transform3DInterpolationMode.Linear;
                    var drawMode = (item.InterpolationMode == InterpolationModeType.NearestNeighbor) ? InterpolationMode.NearestNeighbor : InterpolationMode.Linear;

                    chain.ScaleEffect.SetValue((int)ScaleProperties.InterpolationMode, scaleMode);
                    chain.ScaleEffect.SetValue((int)ScaleProperties.Scale, new Vector2(face.TargetWidth / faceW, face.TargetHeight / faceH));
                    chain.ScaleEffect.SetValue((int)ScaleProperties.CenterPoint, faceCenter);
                    chain.TransformEffect.SetValue((int)Transform3DProperties.InterpolationMode, transMode);

                    if (item.EnableLighting)
                    {
                        Vector3 rotatedNormal = Vector3.TransformNormal(face.BaseNormal, localRotation);
                        float intensity = Vector3.Dot(rotatedNormal, Vector3.Normalize(new Vector3(-1, -1, 1)));
                        float brightness = 0.4f + 0.6f * Math.Clamp((intensity + 1f) / 2f, 0f, 1f);
                        chain.ColorEffect.Matrix = new Matrix5x4 { M11 = brightness, M22 = brightness, M33 = brightness, M44 = 1f };
                    }
                    else { chain.ColorEffect.Matrix = Matrix5x4Identity; }

                    chain.TransformEffect.TransformMatrix = faceOriginReset * face.LocalTransform * m_internalDraw;
                    dc.DrawImage(chain.Output, interpolationMode: drawMode);
                }
            }
            dc.EndDraw();
            dc.Target = null;
            commandList.Close();

            return drawDesc with { Draw = drawDesc.Draw with { X = tx, Y = ty, Z = -tz }, Rotation = Vector3.Zero, Camera = Matrix4x4.Identity };
        }

        public void SetInput(ID2D1Image? input) => this.input = input;

        // 入力をクリアする際にエフェクト側の参照も外す
        public void ClearInput()
        {
            this.input = null;
            foreach (var chain in faceChains) chain.ClearInput();
        }

        public void Dispose()
        {
            // キャッシュビットマップの解放
            foreach (var bmp in bitmapCache.Values) bmp?.Dispose();
            bitmapCache.Clear();

            // WICファクトリの解放
            wicFactory?.Dispose();

            // エフェクトの解放（前に入力をクリア）
            foreach (var chain in faceChains)
            {
                chain.ClearInput();
                chain.Dispose();
            }

            disposer.Dispose();
            if (commandList != null)
            {
                commandList.Dispose();
                commandList = null;
            }
        }
    }

    internal class FaceEffectChain : IDisposable
    {
        public Scale ScaleEffect { get; }
        public Vortice.Direct2D1.Effects.ColorMatrix ColorEffect { get; }
        public Transform3D TransformEffect { get; }
        public FaceEffectChain(ID2D1DeviceContext dc)
        {
            ScaleEffect = new Scale(dc);
            ColorEffect = new Vortice.Direct2D1.Effects.ColorMatrix(dc);
            TransformEffect = new Transform3D(dc);
            ColorEffect.SetInput(0, ScaleEffect.Output, true);
            TransformEffect.SetInput(0, ColorEffect.Output, true);
        }
        public void SetInput(ID2D1Image? input) => ScaleEffect.SetInput(0, input, true);
        public void ClearInput() => ScaleEffect.SetInput(0, null, true);

        public void Dispose()
        {
            ScaleEffect.Dispose();
            ColorEffect.Dispose();
            TransformEffect.Dispose();
        }
        public ID2D1Image Output => TransformEffect.Output;
    }

    struct CubeFace
    {
        public Matrix4x4 LocalTransform;
        public Vector3 BaseNormal;
        public float SortKey;
        public float TargetWidth;
        public float TargetHeight;
        public string Path;
        public CubeFace(float w, float h, Matrix4x4 transform, Vector3 normal, Vector3 localEye, string path)
        {
            TargetWidth = w; TargetHeight = h; LocalTransform = transform; BaseNormal = normal; Path = path;
            SortKey = Vector3.DistanceSquared(Vector3.Transform(Vector3.Zero, transform), localEye);
        }
    }
}