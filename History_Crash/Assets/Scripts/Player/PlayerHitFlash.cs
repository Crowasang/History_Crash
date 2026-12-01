using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 플레이어 피격 효과.
/// 맞는 순간 몸이 잠깐 빨갛게 번쩍이고, 무적 시간(Health, 1초) 동안 깜빡입니다.
/// - IHealthReadOnly.OnDamaged를 구독해서 시작하고, 무적이 끝나면 멈춥니다. (Update 없음)
/// - 씬에 따로 붙이지 않아도, 씬이 열리면 PlayerController가 있는 오브젝트에 자동으로 붙습니다.
/// </summary>
[DisallowMultipleComponent]
public class PlayerHitFlash : MonoBehaviour
{
    private const string EMISSION_KEYWORD = "_EMISSION";
    private static readonly int EMISSION_COLOR = Shader.PropertyToID("_EmissionColor");

    // 씬이 매우 어둡고 초록 조명이라, 색을 곱하는 방식은 빨갛게 보이지 않음 → 조명과 상관없이 빛나는 발광(Emission)을 씀
    [Tooltip("맞는 순간 몸에서 나는 빛의 색 (HDR, 세기로 밝기 조절)")]
    [SerializeField, ColorUsage(false, true)] private Color _flashColor = new Color(2f, 0.12f, 0.08f);
    [Tooltip("빨갛게 번쩍이는 시간 (초)")]
    [SerializeField] private float _flashTime = 0.25f;
    [Tooltip("무적 중 깜빡임 간격 (초). 꺼짐·켜짐 한 번씩")]
    [SerializeField] private float _blinkInterval = 0.08f;

    private IHealthReadOnly _health;
    private IInvincible _invincible;
    private Renderer[] _renderers;
    private Color[][] _baseEmissions;   // [렌더러][재질] 원래 발광색
    private bool[] _hidden;
    private MaterialPropertyBlock _block;
    private CancellationTokenSource _cts;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene _scene, LoadSceneMode _mode) => AttachToPlayers();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachToPlayers()
    {
        foreach (var _player in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
        {
            if (!_player.TryGetComponent<PlayerHitFlash>(out _)) _player.gameObject.AddComponent<PlayerHitFlash>();
        }
    }

    private void Awake()
    {
        _health = GetComponent<IHealthReadOnly>();
        _invincible = GetComponent<IInvincible>();
        _block = new MaterialPropertyBlock();

        // 몸(스킨드 메시)과 일반 메시만. 파티클·트레일은 제외
        var _all = GetComponentsInChildren<Renderer>(true);
        _renderers = Array.FindAll(_all, _r => _r is SkinnedMeshRenderer || _r is MeshRenderer);
        _baseEmissions = new Color[_renderers.Length][];
        _hidden = new bool[_renderers.Length];
        for (int _i = 0; _i < _renderers.Length; _i++)
        {
            // 플레이어 전용 재질 복사본에서 발광을 켜 둠 (원래 발광이 없으면 검정이라 평소 모습은 그대로)
            var _mats = _renderers[_i].materials;
            _baseEmissions[_i] = new Color[_mats.Length];
            for (int _m = 0; _m < _mats.Length; _m++)
            {
                var _mat = _mats[_m];
                if (_mat == null || !_mat.HasProperty(EMISSION_COLOR)) continue;
                _baseEmissions[_i][_m] = _mat.IsKeywordEnabled(EMISSION_KEYWORD) ? _mat.GetColor(EMISSION_COLOR) : Color.black;
                _mat.SetColor(EMISSION_COLOR, _baseEmissions[_i][_m]);
                _mat.EnableKeyword(EMISSION_KEYWORD);
            }
        }

        if (_health == null)
        {
            Debug.LogError($"[PlayerHitFlash] {name}에 IHealthReadOnly(Health)가 없습니다.", this);
            enabled = false;
        }
    }

    private void Start()
    {
        if (_health == null) return;
        _health.OnDamaged.Subscribe(_ => Play()).AddTo(this);
        // 죽으면 게임 오버 연출이 이어받으므로 원래 모습으로 되돌림
        _health.OnDeath.Subscribe(_ => Stop()).AddTo(this);
    }

    private void OnDestroy()
    {
        _cts?.Cancel();
        _cts?.Dispose();

        // Awake에서 만든 재질 복사본 정리
        foreach (var _r in _renderers)
        {
            if (_r == null) continue;
            foreach (var _mat in _r.materials) Destroy(_mat);
        }
    }

    private void Play()
    {
        Stop();
        _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        PlayAsync(_cts.Token).Forget();
    }

    private void Stop()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        SetTint(false);
        SetVisible(true);
    }

    private async UniTaskVoid PlayAsync(CancellationToken _token)
    {
        SetTint(true);
        if (await UniTask.Delay(TimeSpan.FromSeconds(_flashTime), cancellationToken: _token).SuppressCancellationThrow()) return;
        SetTint(false);

        // 무적이 남아 있는 동안 깜빡임 (게임 시간 기준이라 일시정지 중에는 멈춤)
        while (_invincible != null && _invincible.IsInvincible)
        {
            SetVisible(false);
            if (await UniTask.Delay(TimeSpan.FromSeconds(_blinkInterval), cancellationToken: _token).SuppressCancellationThrow()) return;
            SetVisible(true);
            if (await UniTask.Delay(TimeSpan.FromSeconds(_blinkInterval), cancellationToken: _token).SuppressCancellationThrow()) return;
        }
        SetVisible(true);
    }

    private void SetTint(bool _on)
    {
        for (int _i = 0; _i < _renderers.Length; _i++)
        {
            var _r = _renderers[_i];
            if (_r == null) continue;
            for (int _m = 0; _m < _baseEmissions[_i].Length; _m++)
            {
                _r.GetPropertyBlock(_block, _m);
                _block.SetColor(EMISSION_COLOR, _on ? _baseEmissions[_i][_m] + _flashColor : _baseEmissions[_i][_m]);
                _r.SetPropertyBlock(_block, _m);
            }
        }
    }

    // 원래 꺼져 있던 렌더러는 건드리지 않도록, 끌 때 켜져 있던 것만 기억했다가 다시 켬
    private void SetVisible(bool _visible)
    {
        for (int _i = 0; _i < _renderers.Length; _i++)
        {
            var _r = _renderers[_i];
            if (_r == null) continue;
            if (!_visible)
            {
                _hidden[_i] = _r.enabled;
                _r.enabled = false;
            }
            else if (_hidden[_i])
            {
                _r.enabled = true;
                _hidden[_i] = false;
            }
        }
    }
}
