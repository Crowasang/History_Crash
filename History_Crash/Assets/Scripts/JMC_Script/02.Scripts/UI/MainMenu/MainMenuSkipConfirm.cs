using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HistoryCrash.UI
{
    /// <summary>
    /// 메인메뉴 도감의 튜토리얼 장에서 '튜토리얼 건너뛰기'(Esc·클릭)를 눌렀을 때 정말 건너뛸지 묻는 작은 양피지 팝업.
    /// - AskAsync()가 true면 건너뛰기, false면 계속 보기. Enter = 건너뛰기, Esc = 계속 보기.
    /// - 글꼴·색은 도감과 같은 잉크(EB Garamond, 한국어는 컴퓨터의 한글 글꼴)와 설정창 장식 그림을 쓴다.
    /// - MainMenuController가 실행 중에 스스로 만든다(씬 수정 없음).
    /// </summary>
    public class MainMenuSkipConfirm : MonoBehaviour
    {
        private const string TEX = "UI/Settings/";
        private static readonly Color INK = new Color32(30, 16, 4, 255);
        private static readonly Color INK_SOFT = new Color32(55, 34, 14, 230);
        private static readonly Color RUBY = new Color32(150, 22, 28, 255);
        private static readonly Color PAPER = new Color32(236, 222, 186, 255);
        private static readonly Vector2 PANEL_SIZE = new Vector2(760f, 380f);

        private Canvas _canvas;
        private CanvasGroup _group;
        private RectTransform _panel;
        private TMP_FontAsset _enFont, _koFont;
        private AudioClip _hoverClip, _pageClip;
        private int _answer;   // 0 = 아직, 1 = 건너뛰기, 2 = 계속 보기
        private TextMeshProUGUI _title, _body;

        private static string TUTORIAL_TITLE => GameLanguage.T("튜토리얼을 건너뛸까요?", "Skip the tutorial?");
        private static string TUTORIAL_BODY => GameLanguage.T("남은 튜토리얼 장을 넘기고 바로 모험을 시작합니다.\n조작법은 게임 중 Esc 설정창에서도 볼 수 있어요.",
                                                              "The remaining tutorial pages will be skipped and the adventure begins.\nYou can still check the controls in the Esc settings menu during the game.");

        /// <summary>팝업 열림 여부</summary>
        public bool IsOpen => _canvas && _canvas.enabled;

        private void Awake()
        {
            _enFont = Resources.Load<TMP_FontAsset>(TEX + "Font/EBGaramond_BoldItalic_SDF");
            _koFont = GameLanguage.IsKorean ? PauseSettingsUI.KoreanFont() : null;
            _hoverClip = Resources.Load<AudioClip>(TEX + "UI_Settings_Hover");
            _pageClip = Resources.Load<AudioClip>(TEX + "UI_PageTurn");
            Build();
            _canvas.enabled = false;
        }

        /// <summary>팝업을 띄우고 고를 때까지 기다림. 건너뛰기면 true. 제목·설명을 비우면 튜토리얼 건너뛰기 문구</summary>
        public async UniTask<bool> AskAsync(CancellationToken _token, string _titleText = null, string _bodyText = null)
        {
            _answer = 0;
            _title.text = _titleText ?? TUTORIAL_TITLE;
            _body.text = _bodyText ?? TUTORIAL_BODY;
            _canvas.enabled = true;
            _group.interactable = _group.blocksRaycasts = true;
            PlaySfx(_pageClip, 0.7f);
            _group.DOKill(); _panel.DOKill();
            _group.alpha = 0f; _panel.localScale = Vector3.one * 0.9f;
            _group.DOFade(1f, 0.18f).SetUpdate(true).SetLink(gameObject);
            _panel.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);

            // 연 Esc 입력이 바로 '계속 보기'로 이어지지 않게 한 프레임 넘김
            await UniTask.NextFrame(_token);
            while (_answer == 0)
            {
                var _kb = Keyboard.current;
                if (_kb != null && _kb.escapeKey.wasPressedThisFrame) _answer = 2;
                else if (_kb != null && (_kb.enterKey.wasPressedThisFrame || _kb.numpadEnterKey.wasPressedThisFrame)) _answer = 1;
                if (_answer == 0) await UniTask.NextFrame(_token);
            }

            bool _skip = _answer == 1;
            _group.interactable = _group.blocksRaycasts = false;
            _group.DOFade(0f, 0.15f).SetUpdate(true).SetLink(gameObject);
            await UniTask.Delay(System.TimeSpan.FromSeconds(0.15f), DelayType.UnscaledDeltaTime, cancellationToken: _token);
            _canvas.enabled = false;
            // 닫은 Esc·Enter가 도감의 다음 입력(다음 장·건너뛰기)으로 새지 않게 한 프레임 더
            await UniTask.NextFrame(_token);
            return _skip;
        }

        // ================= 화면 구성 =================
        private void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 200;   // 도감(10) 위, 게임 전환(1000) 아래
            var _scaler = gameObject.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1920f, 1080f); _scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();

            var _dim = NewImage("Dim", transform, null);
            Stretch(_dim.rectTransform);
            _dim.color = new Color(0.02f, 0.015f, 0.01f, 0.55f);
            _dim.raycastTarget = true;   // 뒤의 책갈피가 눌리지 않게

            // 양피지 카드: 잉크 테두리 + 안쪽 종이
            var _border = NewImage("Border", transform, null);
            _border.color = INK;
            _panel = _border.rectTransform;
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = PANEL_SIZE;
            var _paper = NewImage("Paper", _panel, null);
            _paper.color = PAPER;
            var _pr = _paper.rectTransform; Stretch(_pr); _pr.offsetMin = new Vector2(5f, 5f); _pr.offsetMax = new Vector2(-5f, -5f);

            _title = Label(_pr, TUTORIAL_TITLE, 70f, 40f, INK);
            Ornament(_pr, 118f);
            _body = Label(_pr, TUTORIAL_BODY, 178f, 24f, INK_SOFT, 680f, 90f);

            var _skip = Label(_pr, GameLanguage.T("건너뛰기", "Skip"), 285f, 34f, INK, 260f);
            _skip.rectTransform.anchoredPosition += new Vector2(-170f, 0f);
            MakeButton(_skip, () => _answer = 1);
            var _stay = Label(_pr, GameLanguage.T("계속 보기", "Keep Reading"), 285f, 34f, INK, 260f);
            _stay.rectTransform.anchoredPosition += new Vector2(170f, 0f);
            MakeButton(_stay, () => _answer = 2);
            Label(_pr, GameLanguage.T("Enter  건너뛰기   ·   Esc  계속 보기", "Enter  Skip   ·   Esc  Keep reading"), 338f, 18f, INK_SOFT, 600f);
        }

        // 구분선 가운데에 마름모 장식(설정창 그림)
        private void Ornament(RectTransform _parent, float _top)
        {
            var _line = NewImage("Line", _parent, Sprite("UI_Settings_Line"));
            _line.color = _line.sprite ? Color.white : INK_SOFT;
            PlaceTop(_line.rectTransform, _top, 420f, 2f);
            var _dia = NewImage("Diamond", _parent, Sprite("UI_Settings_Diamond"));
            _dia.color = _dia.sprite ? Color.white : INK;
            PlaceTop(_dia.rectTransform, _top, 12f, 12f);
        }

        private TextMeshProUGUI Label(RectTransform _parent, string _text, float _top, float _size, Color _color, float _w = 700f, float _h = 0f)
        {
            var _go = new GameObject("Label", typeof(RectTransform));
            _go.transform.SetParent(_parent, false);
            var _t = _go.AddComponent<TextMeshProUGUI>();
            bool _hangul = false;
            foreach (char _c in _text) if (_c >= 0xAC00 && _c <= 0xD7A3) { _hangul = true; break; }
            // 한글은 한글 글꼴(조금 작게), 영어는 EB Garamond (도감 글자와 같은 규칙)
            if (_hangul && _koFont) { _t.font = _koFont; _size *= 0.82f; }
            else if (_enFont) _t.font = _enFont;
            _t.text = _text; _t.fontSize = _size; _t.color = _color;
            _t.alignment = TextAlignmentOptions.Center; _t.textWrappingMode = TextWrappingModes.Normal;
            _t.lineSpacing = 8f; _t.raycastTarget = false;
            PlaceTop(_t.rectTransform, _top, _w, _h > 0f ? _h : _size * 1.7f);
            return _t;
        }

        private void MakeButton(TextMeshProUGUI _label, System.Action _onClick)
        {
            _label.raycastTarget = true;
            var _btn = _label.gameObject.AddComponent<Button>();
            _btn.transition = Selectable.Transition.None;
            _btn.onClick.AddListener(() => _onClick());
            var _et = _label.gameObject.AddComponent<EventTrigger>();
            var _enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            _enter.callback.AddListener(_ => { PlaySfx(_hoverClip, 0.6f); _label.color = RUBY; _label.transform.DOScale(1.08f, 0.12f).SetUpdate(true).SetLink(_label.gameObject); });
            var _exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            _exit.callback.AddListener(_ => { _label.color = INK; _label.transform.DOScale(1f, 0.12f).SetUpdate(true).SetLink(_label.gameObject); });
            _et.triggers.Add(_enter); _et.triggers.Add(_exit);
        }

        private static void PlaySfx(AudioClip _clip, float _volume)
        {
            if (_clip && SoundManager.Instance) SoundManager.Instance.PlaySfx(_clip, _volume);
        }

        private static Sprite Sprite(string _n) { return Resources.Load<Sprite>(TEX + _n); }

        private static Image NewImage(string _name, Transform _parent, Sprite _s)
        {
            var _go = new GameObject(_name, typeof(RectTransform));
            _go.transform.SetParent(_parent, false);
            var _i = _go.AddComponent<Image>(); _i.sprite = _s; _i.raycastTarget = false;
            return _i;
        }

        // 위쪽 가운데 기준: 위에서 _top 아래에 중심이 오는 _w×_h 칸
        private static void PlaceTop(RectTransform _rt, float _top, float _w, float _h)
        {
            _rt.anchorMin = _rt.anchorMax = new Vector2(0.5f, 1f); _rt.pivot = new Vector2(0.5f, 0.5f);
            _rt.anchoredPosition = new Vector2(0f, -_top); _rt.sizeDelta = new Vector2(_w, _h);
        }

        private static void Stretch(RectTransform _rt)
        {
            _rt.anchorMin = Vector2.zero; _rt.anchorMax = Vector2.one; _rt.offsetMin = _rt.offsetMax = Vector2.zero;
        }
    }
}
