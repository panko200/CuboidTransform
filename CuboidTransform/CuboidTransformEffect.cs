using System.ComponentModel.DataAnnotations;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Exo;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;
using YukkuriMovieMaker.Settings;

namespace CuboidTransform
{
    public enum SizeMode
    {
        [Display(Name = "手動")] Manual,
        [Display(Name = "画像サイズに合わせる")] AutoSize
    }

    public enum InterpolationModeType
    {
        [Display(Name = "滑らか")] Linear,
        [Display(Name = "ドット絵")] NearestNeighbor
    }

    [VideoEffect("直方体化", ["配置"],["立体", "直方体", "Cube"])]
    internal class CuboidTransformEffect : VideoEffectBase
    {
        public override string Label => "直方体化";

        [Display(GroupName = "サイズ", Name = "指定方法", Description = "手動でサイズを決めるか、画像サイズに合わせるかです。\n画像サイズに合わせる場合、奥行き以外のパラメータは意味を持ちません。")]
        [EnumComboBox]
        public SizeMode SizeMode { get => sizeMode; set => Set(ref sizeMode, value); }
        private SizeMode sizeMode = SizeMode.AutoSize;

        [Display(GroupName = "サイズ", Name = "幅", Description = "横幅です。")]
        [AnimationSlider("F0", "px", 0, 1000)]
        public Animation Width { get; } = new Animation(200, 0, 10000);

        [Display(GroupName = "サイズ", Name = "高さ", Description = "縦幅です。")]
        [AnimationSlider("F0", "px", 0, 1000)]
        public Animation Height { get; } = new Animation(200, 0, 10000);

        [Display(GroupName = "サイズ", Name = "奥行き", Description = "奥行きの長さです。")]
        [AnimationSlider("F0", "px", 0, 1000)]
        public Animation Depth { get; } = new Animation(200, 0, 10000);

        [Display(GroupName = "描画", Name = "簡易ライティング", Description = "ガチで簡易ライティングです。\nどっち向いてるかがわからなくなったとき、利用してください。")]
        [ToggleSlider]
        public bool EnableLighting { get => enableLighting; set => Set(ref enableLighting, value); }
        private bool enableLighting = false;

        [Display(GroupName = "描画", Name = "補間モード", Description = "ドット絵の場合は『ドット絵』を選択してください。\nドット絵の場合、補間を完全に無効にします。")]
        [EnumComboBox]
        public InterpolationModeType InterpolationMode { get => interpolationMode; set => Set(ref interpolationMode, value); }
        private InterpolationModeType interpolationMode = InterpolationModeType.Linear;

        [Display(GroupName = "表示面", Name = "前面", Description = "前面を表示するか否か。")]
        [ToggleSlider]
        public bool ShowFront { get => showFront; set => Set(ref showFront, value); }
        private bool showFront = true;
        [Display(GroupName = "表示面", Name = "背面", Description = "背面を表示するか否か。")]
        [ToggleSlider]
        public bool ShowBack { get => showBack; set => Set(ref showBack, value); }
        private bool showBack = true;
        [Display(GroupName = "表示面", Name = "左面", Description = "左面を表示するか否か。")]
        [ToggleSlider]
        public bool ShowLeft { get => showLeft; set => Set(ref showLeft, value); }
        private bool showLeft = true;
        [Display(GroupName = "表示面", Name = "右面", Description = "右面を表示するか否か。")]
        [ToggleSlider]
        public bool ShowRight { get => showRight; set => Set(ref showRight, value); }
        private bool showRight = true;
        [Display(GroupName = "表示面", Name = "上面", Description = "上面を表示するか否か。")]
        [ToggleSlider]
        public bool ShowTop { get => showTop; set => Set(ref showTop, value); }
        private bool showTop = true;
        [Display(GroupName = "表示面", Name = "下面", Description = "下面を表示するか否か。")]
        [ToggleSlider]
        public bool ShowBottom { get => showBottom; set => Set(ref showBottom, value); }
        private bool showBottom = true;

        [Display(GroupName = "テクスチャ", Name = "個別画像を使用する", Description = "テクスチャを使うか否か。")]
        [ToggleSlider]
        public bool UseIndividualFaces { get => useIndividualFaces; set => Set(ref useIndividualFaces, value); }
        private bool useIndividualFaces = false;

        [Display(GroupName = "テクスチャ", Name = "前面", Description = "前面のテクスチャです。")]
        [FileSelector(FileGroupType.ImageItem)]
        public string FrontPath { get => frontPath; set => Set(ref frontPath, value); }
        private string frontPath = "";

        [Display(GroupName = "テクスチャ", Name = "背面", Description = "背面のテクスチャです。")]
        [FileSelector(FileGroupType.ImageItem)]
        public string BackPath { get => backPath; set => Set(ref backPath, value); }
        private string backPath = "";

        [Display(GroupName = "テクスチャ", Name = "左面", Description = "左面のテクスチャです。")]
        [FileSelector(FileGroupType.ImageItem)]
        public string LeftPath { get => leftPath; set => Set(ref leftPath, value); }
        private string leftPath = "";

        [Display(GroupName = "テクスチャ", Name = "右面", Description = "右面のテクスチャです。")]
        [FileSelector(FileGroupType.ImageItem)]
        public string RightPath { get => rightPath; set => Set(ref rightPath, value); }
        private string rightPath = "";

        [Display(GroupName = "テクスチャ", Name = "上面", Description = "上面のテクスチャです。")]
        [FileSelector(FileGroupType.ImageItem)]
        public string TopPath { get => topPath; set => Set(ref topPath, value); }
        private string topPath = "";

        [Display(GroupName = "テクスチャ", Name = "下面", Description = "下面のテクスチャです。")]
        [FileSelector(FileGroupType.ImageItem)]
        public string BottomPath { get => bottomPath; set => Set(ref bottomPath, value); }
        private string bottomPath = "";

        

        public override IVideoEffectProcessor CreateVideoEffect(IGraphicsDevicesAndContext devices)
        {
            return new CuboidTransformEffectProcessor(devices, this);
        }

        protected override IEnumerable<IAnimatable> GetAnimatables() => [Width, Height, Depth];

        public override IEnumerable<string> CreateExoVideoFilters(int keyFrameIndex, ExoOutputDescription exoOutputDescription) => [];
    }
}