using System;
using System.Collections;
using Gp.PublishSdk;
using SanGuo.Platform;
using UnityEngine;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》统一合规启动 Loading 页（薄壳委托 com.gp.publish-sdk 内置 PublishLoadingView，100% 对齐工作室 loading-screen-standard v2.0）：
    /// - 与微信小游戏封面共用同一张 1080×1920 合成底图（loading-cover.json + compose_loading_cover.py 生成），
    ///   含官方 T/CADPA 绿底 8+ 徽章、雕塑玉金 Logo、玉金进度槽、无缝青墨底板、48 字《健康游戏忠告》与著作权人声明；
    /// - 全屏 noBorder 铺满、RectMask2D 流光进度条、底部正中动态版本号 AppVersionInfo.Display、首帧落屏后自动 WxLoadingPage.Hide()
    ///   无缝接管与 SetProgressForInspect 审计/软著定帧契约，全部由基础包统一承载，零重复手绘代码！
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        public const float MinSeconds = PublishLoadingView.DefaultMinSeconds;
        public const float WeChatHandoffMinSeconds = PublishLoadingView.DefaultWeChatHandoffMinSeconds;

        public const string CopyrightOwner = CloudConfig.CopyrightHolder;
        public const string AgeRatingLabel = ComplianceConstants.CadpaAge8;
        public const string HealthAdviceText = ComplianceConstants.HealthGameNotice;
        public static string CopyrightNoticeText => $"著作权人：{CopyrightOwner}  |  适龄提示：{AgeRatingLabel}  |  {AppVersionInfo.Display}";

        public const float ArtW = PublishLoadingView.ArtW;
        public const float ArtH = PublishLoadingView.ArtH;
        public const float BarW = PublishLoadingView.DefaultBarW;
        public const float BarH = PublishLoadingView.DefaultBarH;
        public const float BarBottom = PublishLoadingView.DefaultBarBottom;
        public const float TextBottom = PublishLoadingView.DefaultTextBottom;
        public const float TextHeight = PublishLoadingView.DefaultTextHeight;
        public const float VersionCenterBottom = PublishLoadingView.DefaultVersionCenterBottom;

        private PublishLoadingView _view;
        public bool IsDone { get; private set; }

        public static void SuppressAutoHide() => PublishLoadingView.SuppressAutoHide();

        public static void HideWeChatCover() => WxLoadingPage.Hide();

        public static LoadingScreen Open(Transform host, RectTransform parentRoot, bool boot = true)
        {
            var go = new GameObject("SanGuoLoadingScreen");
            if (host != null) go.transform.SetParent(host, false);
            var screen = go.AddComponent<LoadingScreen>();
            var statusFont = Resources.Load<Font>("Fonts/Heavy") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var versionFont = Resources.Load<Font>("Fonts/Bold") ?? statusFont;

            screen._view = PublishLoadingView.Open(new PublishLoadingOptions
            {
                ParentRoot = parentRoot,
                UseFullCanvas = true,
                Boot = boot,
                AutoHideWeChatCover = true,
                CoverResourcePath = "Art/UI/loading_cover",
                BarFillResourcePath = "Art/UI/loading_bar_fill",
                BarHeadResourcePath = "Art/UI/loading_bar_head",
                CopyrightOwner = CopyrightOwner,
                AgeRatingLabel = AgeRatingLabel,
                CompleteText = "点兵出征",
                DefaultPhaseText = "正在初始化青瓷沙盘...",
                WeChatHandoffPhaseText = "正在验证主公账号与云档...",
                StatusFont = statusFont,
                VersionFont = versionFont,
                BackdropColor = new Color(0.039f, 0.106f, 0.102f, 1f),
                StatusTextColor = new Color(0.961f, 0.925f, 0.839f, 1f),
                VersionTextColor = new Color(0.922f, 0.902f, 0.816f, 0.86f),
                BarFallbackFillColor = new Color(0.910f, 0.722f, 0.306f, 1f),
                HeadFallbackGlowColor = new Color(1.00f, 0.918f, 0.678f, 0.90f),
                BarW = BarW,
                BarH = BarH,
                BarBottom = BarBottom,
                TextBottom = TextBottom,
                TextHeight = TextHeight,
                VersionCenterBottom = VersionCenterBottom,
                MinSeconds = MinSeconds,
                WeChatHandoffMinSeconds = WeChatHandoffMinSeconds,
            }, go.transform);
            return screen;
        }

        public void SetFill(float p, string phaseLabel = null) => _view?.SetFill(p, phaseLabel);

        public void SetProgressProvider(Func<float> provider, string phaseLabel = null) =>
            _view?.SetProgressProvider(provider, phaseLabel);

        public void SetProgressForInspect(float progress, string phaseLabel = null, string fixedTip = null)
        {
            IsDone = false;
            _view?.SetProgressForInspect(progress, phaseLabel, fixedTip);
        }

        public void BringToFront() => _view?.BringToFront();

        public void HideImmediate()
        {
            IsDone = true;
            if (_view != null) _view.HideImmediate();
            Destroy(gameObject);
        }

        public IEnumerator WaitMin()
        {
            if (_view != null) yield return _view.WaitMin();
        }

        public IEnumerator FadeOut()
        {
            if (_view != null) yield return _view.FadeOut();
            IsDone = true;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            IsDone = true;
            if (_view != null) Destroy(_view.gameObject);
        }
    }
}
