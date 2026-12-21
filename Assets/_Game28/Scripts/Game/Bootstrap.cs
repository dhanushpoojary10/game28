using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// The only component in the Main scene. It builds the canvas, the event system and the game from code,
    /// so the whole UI can be changed by editing scripts.
    /// </summary>
    public sealed class Bootstrap : MonoBehaviour
    {
        RectTransform safeRoot;
        Rect lastSafe;
        Vector2Int lastScreen;

        void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.Clamp(Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value), 60, 120);
            Screen.orientation = ScreenOrientation.Portrait;

            var art = Resources.Load<ArtLibrary>("Game28ArtLibrary");
            if (art == null)
            {
                Debug.LogError("Game28ArtLibrary is missing. Run the menu Game28 > Setup Project once.");
                return;
            }

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Theme.Felt3;
            cam.orthographic = true;

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = 5;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 |
                                              AdditionalCanvasShaderChannels.TexCoord3;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 2340);
            // Expand: the 1080 x 2340 stage always fits. Taller phones get extra height, wider ones scale down.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100f;

            // Full-bleed background, then a safe-area root that keeps content clear of notches and system bars.
            var bg = UIKit.Img(canvasGo.transform, "Backdrop", null, Theme.Felt3);
            UIKit.Fill(bg.rectTransform);
            safeRoot = UIKit.NewRect("SafeArea", canvasGo.transform);
            UIKit.Fill(safeRoot);

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                var module = es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                module.AssignDefaultActions();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            ApplySafeArea();
            var controller = new GameObject("Game28").AddComponent<GameController>();
            controller.Init(art, safeRoot);
        }

        void Update()
        {
            if (safeRoot == null) return;
            if (Screen.safeArea != lastSafe || Screen.width != lastScreen.x || Screen.height != lastScreen.y) ApplySafeArea();
        }

        void ApplySafeArea()
        {
            var sa = Screen.safeArea;
            lastSafe = sa;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
#if UNITY_EDITOR
            // testing aid: g28.fakeinset takes that many screen pixels off the top, as a phone's camera cut-out does
            float fakeInset = UnityEditor.EditorPrefs.GetFloat("g28.fakeinset", 0f);
            if (fakeInset > 0f) sa.yMax = Mathf.Max(sa.yMin + 1f, sa.yMax - fakeInset);
#endif
            safeRoot.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safeRoot.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            safeRoot.offsetMin = Vector2.zero;
            safeRoot.offsetMax = Vector2.zero;
        }
    }
}
