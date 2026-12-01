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
    /// 메인메뉴 도감에서 '튜토리얼 건너뛰기'·'모두 건너뛰기'(Esc·클릭)를 눌렀을 때 정말 건너뛸지 묻는 팝업.
    /// - 찢긴 가장자리의 가로 양피지(Art/Resources/UI/Parchment/UI_Parchment, 원본 Art/UI/Parchment)가 두루마리처럼 펼쳐짐.
    /// - 위에 질문, 가운데 설명, 아래에 '건너뛰기 · 계속 보기'를 나란히.
    /// - AskAsync()가 true면 건너뛰기, false면 계속 보기. Enter = 건너뛰기, Esc = 계속 보기.
    /// - 글꼴·색은 도감과 같은 잉크(EB Garamond, 한국어는 컴퓨터의 한글 글꼴), 고른 글자는 루비색(설정창과 같음).
    /// - MainMenuController가 실행 중에 스스로 만든다(씬 수정 없음).
    /// </summary>
    public class MainMenuSkipConfirm : MonoBehaviour
    {
        private const string TEX = "UI/Settings/";
        private const string PARCHMENT = "UI/Parchment/UI_Parchment";
        private static readonly Color INK = new Color32(30, 16, 4, 255);
        private static readonly Color INK_SOFT = new Color32(48, 28, 10, 240);
        private static readonly Color RUBY = new Color32(140, 18, 22, 255);
        private static readonly Color PAPER = new Color32(196, 160, 112, 255);   // 그림이 없을 때(에셋 미공유) 대신 쓰는 종이색
        private static readonly Vector2 SHEET_PX = new Vector2(1024f, 400f);       // 양피지 그림 크기(아래 좌표의 기준)

        [SerializeField, Tooltip("양피지 표시 너비(기준 해상도 1920×1080의 px)")] private float _sheetWidth = 1080f;
        [SerializeField, Range(0f, 1f)] private float _dim = 0.6f;
        [SerializeField, Tooltip("펼쳐지는 시간(초)")] private float _openTime = 0.38f;

        private Canvas _canvas;
        private CanvasGroup _group, _contentGroup;
        private RectTransform _sheet;
        private Image _dimImg;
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
            SetText(_title, _titleText ?? TUTORIAL_TITLE, 48f);
            SetText(_body, _bodyText ?? TUTORIAL_BODY, 24f);
            _canvas.enabled = true;
            _group.interactable = _group.blocksRaycasts = true;
            PlaySfx(_pageClip, 0.9f);

            // 두루마리처럼 가운데에서 위아래로 펼쳐지고, 다 펼쳐지면 글자가 번져 나타남
            _group.DOKill(); _sheet.DOKill(); _dimImg.DOKill(); _contentGroup.DOKill();
            _group.alpha = 1f;
            _dimImg.color = new Color(0f, 0f, 0f, 0f);
            _dimImg.DOFade(_dim, 0.2f).SetUpdate(true).SetLink(gameObject);
            _sheet.localScale = new Vector3(1f, 0.04f, 1f);
            _contentGroup.alpha = 0f;
            DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(_sheet.DOScaleY(1f, _openTime).SetEase(Ease.OutBack, 1.2f))
                .Append(_contentGroup.DOFade(1f, 0.18f));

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
            // 닫을 때: 글자가 걷히고 위아래로 말려 들어감
            _contentGroup.DOFade(0f, 0.1f).SetUpdate(true).SetLink(gameObject);
            _sheet.DOScaleY(0.04f, 0.2f).SetEase(Ease.InCubic).SetUpdate(true).SetLink(gameObject);
            _group.DOFade(0f, 0.2f).SetEase(Ease.InQuad).SetUpdate(true).SetLink(gameObject);
            await UniTask.Delay(System.TimeSpan.FromSeconds(0.2f), DelayType.UnscaledDeltaTime, cancellationToken: _token);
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

            _dimImg = NewGraphic<Image>("Dim", transform);
            Stretch(_dimImg.rectTransform);
            _dimImg.raycastTarget = true;   // 뒤의 책갈피·글자가 눌리지 않게

            // 양피지(기준 크기 = 그림 px, 화면에서는 _sheetWidth에 맞춤)
            var _sheetGo = new GameObject("Sheet", typeof(RectTransform));
            _sheet = (RectTransform)_sheetGo.transform; _sheet.SetParent(transform, false);
            _sheet.anchorMin = _sheet.anchorMax = _sheet.pivot = new Vector2(0.5f, 0.5f);
            _sheet.sizeDelta = SHEET_PX;
            var _sheetScale = _sheetWidth / SHEET_PX.x;
            var _holder = new GameObject("Scaled", typeof(RectTransform)).GetComponent<RectTransform>();
            // 펼침 연출(Sheet의 Y 크기)과 표시 크기를 나눠 둠
            _holder.SetParent(_sheet, false); _holder.anchorMin = _holder.anchorMax = _holder.pivot = new Vector2(0.5f, 0.5f);
            _holder.sizeDelta = SHEET_PX; _holder.localScale = Vector3.one * _sheetScale;

            var _tex = Resources.Load<Texture2D>(PARCHMENT);
            // 그림자: 같은 찢긴 모양을 검게 해서 살짝 아래·오른쪽에
            var _shadow = NewGraphic<RawImage>("Shadow", _holder);
            Stretch(_shadow.rectTransform); _shadow.rectTransform.anchoredPosition = new Vector2(10f, -14f);
            _shadow.texture = _tex; _shadow.color = _tex ? new Color(0f, 0f, 0f, 0.55f) : Color.clear;
            var _paper = NewGraphic<RawImage>("Paper", _holder);
            Stretch(_paper.rectTransform);
            _paper.texture = _tex; _paper.color = _tex ? Color.white : PAPER;

            // 글자·버튼은 펼쳐진 뒤에 나타나도록 한 묶음
            var _content = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            _content.SetParent(_holder, false); Stretch(_content);
            _contentGroup = _content.GetComponent<CanvasGroup>();

            _title = Label(_content, "Title", 512f, 96f, 800f, 70f, INK);
            Ornament(_content, 512f, 146f, 380f);
            _body = Label(_content, "Body", 512f, 204f, 880f, 90f, INK_SOFT);
            _body.lineSpacing = 8f;

            var _skip = Label(_content, "Skip", 512f - 190f, 276f, 320f, 56f, INK);
            SetText(_skip, GameLanguage.T("건너뛰기", "Skip"), 34f);
            MakeButton(_skip, () => _answer = 1);
            var _dia = NewGraphic<Image>("Diamond", _content);
            _dia.sprite = Resources.Load<Sprite>(TEX + "UI_Settings_Diamond");
            _dia.color = _dia.sprite ? Color.white : INK;
            Place(_dia.rectTransform, 512f, 276f, 12f, 12f);
            var _stay = Label(_content, "Stay", 512f + 190f, 276f, 320f, 56f, INK);
            SetText(_stay, GameLanguage.T("계속 보기", "Keep Reading"), 34f);
            MakeButton(_stay, () => _answer = 2);

            var _hint = Label(_content, "Hint", 512f, 336f, 600f, 30f, INK_SOFT);
            SetText(_hint, GameLanguage.T("Enter  건너뛰기   ·   Esc  계속 보기", "Enter  Skip   ·   Esc  Keep reading"), 18f);
        }

        // 가로줄 가운데에 마름모 장식(설정창 그림)
        private static void Ornament(RectTransform _parent, float _x, float _y, float _w)
        {
            var _line = NewGraphic<Image>("Line", _parent);
            _line.sprite = Resources.Load<Sprite>(TEX + "UI_Settings_Line");
            _line.color = _line.sprite ? Color.white : INK_SOFT;
            Place(_line.rectTransform, _x, _y, _w, 2f);
            var _dia = NewGraphic<Image>("Diamond", _parent);
            _dia.sprite = Resources.Load<Sprite>(TEX + "UI_Settings_Diamond");
            _dia.color = _dia.sprite ? Color.white : INK;
            Place(_dia.rectTransform, _x, _y, 12f, 12f);
        }

        private static TextMeshProUGUI Label(RectTransform _parent, string _name, float _x, float _y, float _w, float _h, Color _color)
        {
            var _t = NewGraphic<TextMeshProUGUI>(_name, _parent);
            _t.color = _color; _t.alignment = TextAlignmentOptions.Center;
            _t.textWrappingMode = TextWrappingModes.NoWrap;
            Place(_t.rectTransform, _x, _y, _w, _h);
            return _t;
        }

        /// <summary>한글이 있으면 한글 글꼴(조금 작게), 없으면 EB Garamond (도감 글자와 같은 규칙)</summary>
        private void SetText(TextMeshProUGUI _t, string _text, float _size)
        {
            bool _hangul = false;
            foreach (char _c in _text) if (_c >= 0xAC00 && _c <= 0xD7A3) { _hangul = true; break; }
            if (_hangul && _koFont) { _t.font = _koFont; _t.fontSize = _size * 0.82f; }
            else { if (_enFont) _t.font = _enFont; _t.fontSize = _size; }
            _t.text = _text;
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

        private static T NewGraphic<T>(string _name, Transform _parent) where T : Graphic
        {
            var _go = new GameObject(_name, typeof(RectTransform));
            _go.transform.SetParent(_parent, false);
            var _g = _go.AddComponent<T>(); _g.raycastTarget = false;
            return _g;
        }

        /// <summary>양피지 그림 px 좌표(왼쪽 위 0,0)의 (x, y)를 가운데로 하는 사각형</summary>
        private static void Place(RectTransform _rt, float _x, float _y, float _w, float _h)
        {
            _rt.anchorMin = _rt.anchorMax = new Vector2(0f, 1f); _rt.pivot = new Vector2(0.5f, 0.5f);
            _rt.anchoredPosition = new Vector2(_x, -_y); _rt.sizeDelta = new Vector2(_w, _h);
        }

        private static void Stretch(RectTransform _rt)
        {
            _rt.anchorMin = Vector2.zero; _rt.anchorMax = Vector2.one; _rt.offsetMin = _rt.offsetMax = Vector2.zero;
        }
    }
}
