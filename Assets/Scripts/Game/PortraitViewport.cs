#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define SANGUO_WX_VP
#endif
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if SANGUO_WX_VP
using WeChatWASM;
#endif

namespace SanGuo.Game
{
    /// <summary>
    /// 严格遵循工作室 portrait-minigame-standard (9:16 / 1080x1920) 与 19.5:9 全面屏安全区标准：
    /// - 宽屏编辑器自动居中 9:16 Pillarbox + 深炭清屏底相机防花屏；
    /// - 3D 沙盘主相机自动按水平视场锁宽，保证双桥与城墙永不左右裁切；
    /// - FitPhone 追踪 canvasRt.rect.size 变化彻底根治首帧双重缩放。
    /// </summary>
    public static class PortraitViewport
    {
        public const float DesignW = 1080f;
        public const float DesignH = 1920f;
        public const float DesignAspect = DesignW / DesignH; // 0.5625

        public static Canvas Canvas { get; private set; }
        public static RectTransform PhoneRoot { get; private set; }
        public static RectTransform FloatLayer { get; private set; }
        public static Camera MainCamera { get; private set; }
        public static float TopSafeDesignPx { get; private set; }
        public static float BottomSafeDesignPx { get; private set; }
        public static event Action SafeAreaChanged;

        static RectTransform _canvasRt;
        static CanvasScaler _scaler;
        static Camera _bgClearCam;
        static float _simTopPx;
        static float _simBottomPx;
        static Vector2Int _lastScreen;
        static Vector2 _lastCanvasSize;
        static Rect _lastSafe;
        static float _baseOrthoSize = 9.4f;

        public static bool TallScreen =>
            Screen.height / Mathf.Max(1f, Screen.width) > (DesignH / DesignW) + 0.02f;

        public static Rect CameraViewport()
        {
            float winAspect = Screen.width / Mathf.Max(1f, Screen.height);
            if (winAspect > DesignAspect + 0.002f)
            {
                float w = DesignAspect / winAspect;
                return new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            return new Rect(0f, 0f, 1f, 1f);
        }

        public static void SetSimulatedSafeInsets(float topPx, float bottomPx)
        {
            _simTopPx = Mathf.Max(0f, topPx);
            _simBottomPx = Mathf.Max(0f, bottomPx);
            ApplyFit(true);
        }

        public static Camera Init(Transform host, float designWorldHalfWidth = 8.15f)
        {
            _baseOrthoSize = designWorldHalfWidth / DesignAspect;

            foreach (var c in UnityEngine.Object.FindObjectsOfType<Camera>())
                c.gameObject.SetActive(false);

            // 1. 底层清屏相机（宽屏编辑器两侧铺深青墨底，无残影花屏）
            var clearGo = new GameObject("DesktopClearCamera");
            clearGo.transform.SetParent(host, false);
            _bgClearCam = clearGo.AddComponent<Camera>();
            _bgClearCam.clearFlags = CameraClearFlags.SolidColor;
            _bgClearCam.backgroundColor = new Color(0.08f, 0.13f, 0.13f, 1f);
            _bgClearCam.cullingMask = 0;
            _bgClearCam.depth = -100;

            // 2. 61.5° 俯视微缩沙盘 3D 正交主相机（9×13 广袤六边形棋盘全图一览无遮挡，兼顾 3D 倒角石砖层次）
            var camGo = new GameObject("MainCamera");
            camGo.transform.SetParent(host, false);
            camGo.tag = "MainCamera";
            MainCamera = camGo.AddComponent<Camera>();
            MainCamera.orthographic = true;
            MainCamera.orthographicSize = _baseOrthoSize;
            MainCamera.nearClipPlane = 0.5f;
            MainCamera.farClipPlane = 95f;
            MainCamera.clearFlags = CameraClearFlags.SolidColor;
            MainCamera.backgroundColor = new Color(0.32f, 0.54f, 0.52f, 1f);
            MainCamera.depth = 10;
            camGo.transform.position = new Vector3(0f, 26.8f, -14.8f);
            camGo.transform.rotation = Quaternion.Euler(61.5f, 0f, 0f);
            camGo.AddComponent<AudioListener>();

            // 3. ScreenSpaceOverlay Canvas + Phone 居中竖屏锁框
            var canvasGo = new GameObject("UiCanvas");
            canvasGo.transform.SetParent(host, false);
            Canvas = canvasGo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.pixelPerfect = true;
            Canvas.sortingOrder = 100;
            _scaler = canvasGo.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(DesignW, DesignH);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = 0f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _canvasRt = canvasGo.GetComponent<RectTransform>();

            var phoneGo = new GameObject("Phone");
            phoneGo.transform.SetParent(canvasGo.transform, false);
            PhoneRoot = phoneGo.AddComponent<RectTransform>();
            phoneGo.AddComponent<RectMask2D>();

            var floatGo = new GameObject("FloatLayer");
            floatGo.transform.SetParent(PhoneRoot, false);
            FloatLayer = floatGo.AddComponent<RectTransform>();
            FloatLayer.anchorMin = Vector2.zero;
            FloatLayer.anchorMax = Vector2.one;
            FloatLayer.offsetMin = Vector2.zero;
            FloatLayer.offsetMax = Vector2.zero;

            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(host, false);
                es.AddComponent<EventSystem>();
                var inp = es.AddComponent<StandaloneInputModule>();
                es.GetComponent<EventSystem>().pixelDragThreshold = Mathf.Max(14, Mathf.RoundToInt(Screen.width * 0.032f));
                _ = inp;
            }

            ApplyFit(true);
            return MainCamera;
        }

        public static void TickFit() => ApplyFit(false);

        static void ApplyFit(bool force)
        {
            if (MainCamera == null || _canvasRt == null || PhoneRoot == null) return;

            var scr = new Vector2Int(Screen.width, Screen.height);
            Vector2 cSize = _canvasRt.rect.size;
            Rect safe = Screen.safeArea;

            if (!force && scr == _lastScreen && (cSize - _lastCanvasSize).sqrMagnitude < 0.5f && safe == _lastSafe)
                return;

            _lastScreen = scr;
            _lastCanvasSize = cSize;
            _lastSafe = safe;

            Rect vp = CameraViewport();
            MainCamera.rect = vp;

            float actualAspect = (scr.x * vp.width) / Mathf.Max(1f, scr.y * vp.height);
            float worldHalfW = _baseOrthoSize * DesignAspect;
            MainCamera.orthographicSize = TallScreen ? (worldHalfW / Mathf.Max(0.35f, actualAspect)) : _baseOrthoSize;

            if (cSize.x < 10f || cSize.y < 10f) return;

            var mask = PhoneRoot.GetComponent<RectMask2D>();
            if (mask != null) mask.enabled = !TallScreen;

            if (!TallScreen)
            {
                TopSafeDesignPx = 0f;
                BottomSafeDesignPx = 0f;
                PhoneRoot.anchorMin = new Vector2(0.5f, 0.5f);
                PhoneRoot.anchorMax = new Vector2(0.5f, 0.5f);
                PhoneRoot.pivot = new Vector2(0.5f, 0.5f);
                PhoneRoot.sizeDelta = new Vector2(DesignW, DesignH);
                PhoneRoot.anchoredPosition = Vector2.zero;
                float s = Mathf.Min(cSize.x / DesignW, cSize.y / DesignH);
                PhoneRoot.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                float topPx = Mathf.Max(_simTopPx, Screen.height - (safe.y + safe.height));
                float botPx = Mathf.Max(_simBottomPx, safe.y);
#if SANGUO_WX_VP
                try
                {
                    var win = WX.GetWindowInfo();
                    var cap = WX.GetMenuButtonBoundingClientRect();
                    if (win != null && win.windowHeight > 100 && cap != null && cap.bottom > 0)
                    {
                        float dpr = Screen.height / (float)win.windowHeight;
                        topPx = Mathf.Max(topPx, ((float)cap.bottom + 8f) * dpr);
                    }
                }
                catch { }
#endif
                float pxToDesign = cSize.y / Mathf.Max(1f, Screen.height);
                TopSafeDesignPx = Mathf.Clamp(topPx * pxToDesign, 0f, 220f);
                BottomSafeDesignPx = Mathf.Clamp(botPx * pxToDesign, 0f, 120f);

                PhoneRoot.anchorMin = Vector2.zero;
                PhoneRoot.anchorMax = Vector2.one;
                PhoneRoot.pivot = new Vector2(0.5f, 0.5f);
                PhoneRoot.localScale = Vector3.one;
                // PhoneRoot 全面屏全出血通顶通底（零顶部黑边空洞！），胶囊与底栏安全区由 DioramaHudView.ApplySafeAreaInsets 精准推让交互层！
                PhoneRoot.offsetMin = Vector2.zero;
                PhoneRoot.offsetMax = Vector2.zero;
            }

            SafeAreaChanged?.Invoke();
        }

        public static Vector2 WorldToPhoneLocal(Vector3 worldPos)
        {
            if (MainCamera == null || FloatLayer == null) return Vector2.zero;
            Vector3 sp = MainCamera.WorldToScreenPoint(worldPos);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(FloatLayer, sp, null, out Vector2 lp);
            return lp;
        }
    }
}
