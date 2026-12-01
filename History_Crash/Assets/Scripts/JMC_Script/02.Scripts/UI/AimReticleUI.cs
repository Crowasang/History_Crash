using HistoryCrash.Cutscene;
using HistoryCrash.Data;
using HistoryCrash.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HistoryCrash.UI
{
    /// <summary>
    /// 화면 한가운데 에임선(나침반 바늘). 색은 가진 속성 오브를 따르고, 오브가 없으면 양피지색.
    /// 씬에 따로 놓지 않아도 BossIntroCutscene.SCENES 씬이 열리면 자동으로 생긴다. 컷씬에서는 다른 HUD와 함께 숨겨진다.
    /// </summary>
    public class AimReticleUI : MonoBehaviour
    {
        private const string TEX = "UI/Aim/UI_Aim_";
        private const float SIZE = 91f;   // 1920×1080 기준(px)
        private static readonly Color NO_ORB = new Color(0.725f, 0.651f, 0.486f), NO_ORB_LIGHT = new Color(0.945f, 0.902f, 0.784f);

        // TODO: 새 조준점 UI를 만들 때까지 화면 가운데 에임을 숨김. 다시 보이게 하려면 true (Claude)
        private static readonly bool ENABLED = true;

        private PlayerLoadout _loadout;
        private Canvas _canvas;
        private RawImage _main, _light;

        // 무기 배지(샘플 '라 큰 배지', 12-01): 에임선 오른쪽 아래, 가진 무기(패턴 A~E) 실루엣 + 속성색 테두리. 무기가 없으면 숨김
        // 에임선 그림 108칸 = 91px → 배지 중심 (60, 54)칸, 지름 72칸
        private const float UNIT = SIZE / 108f;
        private RectTransform _badge;
        private RawImage _badgeRing, _badgeIcon;
        private readonly Texture2D[] _icons = new Texture2D[5];
        private int _shownStaff = -2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }
        private static void OnLoaded(Scene _s, LoadSceneMode _m) { AutoCreate(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ENABLED) return;
            if (System.Array.IndexOf(BossIntroCutscene.SCENES, SceneManager.GetActiveScene().name) < 0) return;
            if (FindFirstObjectByType<AimReticleUI>() || !FindFirstObjectByType<PlayerLoadout>()) return;
            new GameObject("UI_AimReticle").AddComponent<AimReticleUI>();
        }

        private void Awake()
        {
            _loadout = FindFirstObjectByType<PlayerLoadout>();
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5;   // 다른 HUD 아래
            var _scaler = gameObject.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1920f, 1080f);
            _scaler.matchWidthOrHeight = 0.5f;
            _main = Layer("Main");
            _light = Layer("Light");

            _badge = new GameObject("WeaponBadge", typeof(RectTransform)).GetComponent<RectTransform>();
            _badge.SetParent(transform, false);
            _badge.anchoredPosition = new Vector2(60f, -54f) * UNIT;
            _badge.sizeDelta = Vector2.one * 72f * UNIT;
            BadgeLayer("Bg");
            _badgeRing = BadgeLayer("Ring");
            _badgeIcon = BadgeLayer("Icon");
            for (int i = 0; i < 5; i++) _icons[i] = Resources.Load<Texture2D>("UI/Aim/UI_AimBadge_" + (char)('A' + i));
            _badge.gameObject.SetActive(false);
        }

        private RawImage BadgeLayer(string _name)
        {
            var _img = new GameObject(_name, typeof(RectTransform)).AddComponent<RawImage>();
            _img.transform.SetParent(_badge, false);
            var _r = _img.rectTransform; _r.anchorMin = Vector2.zero; _r.anchorMax = Vector2.one; _r.offsetMin = _r.offsetMax = Vector2.zero;
            if (_name != "Icon") _img.texture = Resources.Load<Texture2D>("UI/Aim/UI_AimBadge_" + _name);
            _img.raycastTarget = false;
            return _img;
        }

        private RawImage Layer(string _name)
        {
            var _img = new GameObject(_name, typeof(RectTransform)).AddComponent<RawImage>();
            _img.transform.SetParent(transform, false);
            _img.rectTransform.sizeDelta = Vector2.one * SIZE;
            _img.texture = Resources.Load<Texture2D>(TEX + _name);
            _img.raycastTarget = false;
            return _img;
        }

        private void LateUpdate()
        {
            _canvas.enabled = _loadout && !PauseSettingsUI.IsOpen;
            if (!_canvas.enabled) return;
            Color _c = _loadout.HasOrb ? ElementInfo.Color(_loadout.HeldOrb) : NO_ORB;
            // 속성색 그대로면 물이 어두워서 흰색을 조금 섞음
            _main.color = _loadout.HasOrb ? Color.Lerp(_c, Color.white, 0.2f) : NO_ORB;
            _light.color = _loadout.HasOrb ? Color.Lerp(_c, Color.white, 0.7f) : NO_ORB_LIGHT;

            int _staff = _loadout.HeldStaff;
            if (_staff != _shownStaff)
            {
                _shownStaff = _staff;
                bool _has = _staff >= 0 && _staff < 5 && _icons[_staff];
                _badge.gameObject.SetActive(_has);
                if (_has) _badgeIcon.texture = _icons[_staff];
            }
            if (_badge.gameObject.activeSelf) { _badgeRing.color = _main.color; _badgeIcon.color = _light.color; }   // 테두리 = 에임선 색, 실루엣 = 밝은 면 색
        }
    }
}
