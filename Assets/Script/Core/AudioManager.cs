using System;
using System.Collections.Generic;
using UnityEngine;

namespace ThatGameJam.Core
{
    /// <summary>
    /// 播放 2D 音效的强类型事件。
    /// </summary>
    public readonly struct PlaySfx2DEvent
    {
        public readonly AudioClip Clip;
        public readonly float Volume;
        public readonly float Pitch;

        public PlaySfx2DEvent(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            Clip = clip;
            Volume = volume;
            Pitch = pitch;
        }
    }

    /// <summary>
    /// 播放 3D 音效的强类型事件。
    /// Position 使用世界坐标。
    /// </summary>
    public readonly struct PlaySfx3DEvent
    {
        public readonly AudioClip Clip;
        public readonly Vector3 Position;
        public readonly float Volume;
        public readonly float Pitch;
        public readonly float MinDistance;
        public readonly float MaxDistance;

        public PlaySfx3DEvent(
            AudioClip clip,
            Vector3 position,
            float volume = 1f,
            float pitch = 1f,
            float minDistance = 1f,
            float maxDistance = 20f)
        {
            Clip = clip;
            Position = position;
            Volume = volume;
            Pitch = pitch;
            MinDistance = minDistance;
            MaxDistance = maxDistance;
        }
    }

    /// <summary>
    /// 轻量音频管理器：单条 BGM、BGM 淡入淡出、事件驱动的 2D/3D 音效池。
    /// 所有 Unity 音频 API 都必须在主线程调用。
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private enum BgmFadeMode
        {
            None,
            FadeIn,
            FadeOutToSwitch,
            FadeOutToStop
        }

        [Header("BGM")]
        [SerializeField] private AudioSource _bgmSource = null;
        [SerializeField, Range(0f, 1f)] private float _bgmVolume = 1f;
        [SerializeField, Min(0f)] private float _defaultBgmFadeDuration = 0.5f;

        [Header("SFX")]
        [SerializeField] private GameObject _sfxSourcePrefab = null;
        [SerializeField] private Transform _sfxRoot = null;
        [SerializeField, Range(0f, 1f)] private float _sfxVolume = 1f;
        [SerializeField, Min(0)] private int _sfxPrewarmCount = 8;
        [SerializeField] private AudioClipLibrary _sfxLibrary = null;

        private readonly List<(AudioSource Source, float Volume)> _activeSfx =
            new List<(AudioSource Source, float Volume)>(16);

        private SimplePool _sfxPool;
        private GameObject _runtimeSfxTemplate;
        private EventBus _eventBus;
        private bool _eventsSubscribed;

        private BgmFadeMode _bgmFadeMode;
        private AudioClip _nextBgmClip;
        private float _pendingBgmFadeDuration;
        private float _fadeStartVolume;
        private float _fadeTargetVolume;
        private float _fadeElapsed;
        private float _fadeDuration;

        public AudioClip CurrentBgmClip => _bgmSource == null ? null : _bgmSource.clip;
        public float BgmVolume => _bgmVolume;

        /// <summary>
        /// 将外部共享的 EventBus 注入 AudioManager。
        /// </summary>
        public void Initialize(EventBus eventBus)
        {
            if (eventBus == null)
            {
                throw new ArgumentNullException(nameof(eventBus));
            }

            if (_eventBus == eventBus)
            {
                SubscribeEvents();
                return;
            }

            UnsubscribeEvents();
            _eventBus = eventBus;
            SubscribeEvents();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            EnsureBgmSource();
            StopBgmImmediately();

            if (_sfxLibrary == null)
            {
                _sfxLibrary = Resources.Load<AudioClipLibrary>("Audio/SfxLibrary");
            }

            Transform root = _sfxRoot != null ? _sfxRoot : transform;
            _sfxPool = new SimplePool(root);
            if (_sfxSourcePrefab == null)
            {
                _runtimeSfxTemplate = new GameObject("SFX Source");
                _runtimeSfxTemplate.SetActive(false);
                _runtimeSfxTemplate.transform.SetParent(transform, false);
                _runtimeSfxTemplate.AddComponent<AudioSource>().playOnAwake = false;
            }

            if (_sfxPrewarmCount > 0)
            {
                _sfxPool.Prewarm(_sfxSourcePrefab != null ? _sfxSourcePrefab : _runtimeSfxTemplate,
                    _sfxPrewarmCount);
            }
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            StopAllSfx();
            StopBgm(0f);
            if (_runtimeSfxTemplate != null)
            {
                Destroy(_runtimeSfxTemplate);
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            UpdateBgmFade();
            RecycleFinishedSfx();
        }

        /// <summary>
        /// 播放或切换 BGM。切换时先淡出当前曲目，再淡入新曲目。
        /// fadeDuration 小于 0 时使用 Inspector 中的默认时长。
        /// </summary>
        public void PlayBgm(AudioClip clip, float fadeDuration = -1f)
        {
            EnsureBgmSource();

            if (clip == null)
            {
                StopBgm(fadeDuration);
                return;
            }

            float duration = ResolveFadeDuration(fadeDuration);

            if (_bgmSource.clip == clip)
            {
                _nextBgmClip = null;

                if (_bgmSource.isPlaying)
                {
                    StartFade(_bgmVolume, duration, BgmFadeMode.FadeIn);
                    return;
                }
            }

            _nextBgmClip = clip;
            _pendingBgmFadeDuration = duration;

            if (!_bgmSource.isPlaying || _bgmSource.clip == null)
            {
                StartBgmClip(clip, duration);
                return;
            }

            StartFade(0f, duration, BgmFadeMode.FadeOutToSwitch);
        }

        /// <summary>
        /// 设置 BGM 音量，并立即应用到当前播放源。范围会自动限制在 0 到 1。
        /// </summary>
        public void SetBgmVolume(float volume)
        {
            _bgmVolume = Mathf.Clamp01(volume);
            EnsureBgmSource();

            if (_bgmFadeMode == BgmFadeMode.FadeIn)
            {
                _fadeTargetVolume = _bgmVolume;
            }
            else if (_bgmFadeMode == BgmFadeMode.None)
            {
                _bgmSource.volume = _bgmSource.isPlaying ? _bgmVolume : 0f;
            }
        }

        /// <summary>设置音效总音量，同时更新当前播放的音效。</summary>
        public void SetSfxVolume(float volume)
        {
            _sfxVolume = Mathf.Clamp01(volume);
            foreach (var sound in _activeSfx)
            {
                if (sound.Source != null)
                {
                    sound.Source.volume = sound.Volume * _sfxVolume;
                }
            }
        }

        private void PlaySfx2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            PlaySfx(clip, transform.position, false, volume, pitch, 1f, 20f);
        }

        public void PlayPlayerAttack(EcsAttackMode mode)
        {
            PlaySfx2D(_sfxLibrary == null ? null : _sfxLibrary.GetPlayerAttack(mode));
        }

        public void PlayPlayerDamaged()
        {
            PlaySfx2D(_sfxLibrary == null ? null : _sfxLibrary.PlayerDamaged);
        }

        public void PlayPlayerDodge()
        {
            PlaySfx2D(_sfxLibrary == null ? null : _sfxLibrary.PlayerDodge);
        }

        public void PlayEnemyAttack(EcsEnemyKind kind)
        {
            PlaySfx2D(_sfxLibrary == null ? null : _sfxLibrary.GetEnemyAttack(kind));
        }

        public void PlayEnemyAttackWarning()
        {
            PlaySfx2D(_sfxLibrary == null ? null : _sfxLibrary.EnemyAttackWarning);
        }

        public void PlayEnemyDamaged()
        {
            PlaySfx2D(_sfxLibrary == null ? null : _sfxLibrary.EnemyDamaged);
        }

        public void PlayEnemyDeath()
        {
            PlaySfx2D(_sfxLibrary == null ? null : _sfxLibrary.EnemyDeath);
        }

        /// <summary>
        /// 停止当前 BGM。默认使用 Inspector 中的淡出时长。
        /// </summary>
        public void StopBgm(float fadeDuration = -1f)
        {
            EnsureBgmSource();
            _nextBgmClip = null;

            if (!_bgmSource.isPlaying)
            {
                StopBgmImmediately();
                return;
            }

            float duration = ResolveFadeDuration(fadeDuration);
            if (duration <= 0f)
            {
                StopBgmImmediately();
                return;
            }

            StartFade(0f, duration, BgmFadeMode.FadeOutToStop);
        }

        /// <summary>
        /// 立即回收所有正在播放的音效。
        /// </summary>
        public void StopAllSfx()
        {
            for (int i = _activeSfx.Count - 1; i >= 0; i--)
            {
                AudioSource source = _activeSfx[i].Source;
                if (source != null)
                {
                    source.Stop();
                    source.clip = null;
                    _sfxPool.Despawn(source.gameObject);
                }

                _activeSfx.RemoveAt(i);
            }
        }

        private void HandlePlaySfx2D(PlaySfx2DEvent e)
        {
            PlaySfx2D(e.Clip, e.Volume, e.Pitch);
        }

        private void HandlePlaySfx3D(PlaySfx3DEvent e)
        {
            PlaySfx(
                e.Clip,
                e.Position,
                true,
                e.Volume,
                e.Pitch,
                e.MinDistance,
                e.MaxDistance);
        }

        private void PlaySfx(
            AudioClip clip,
            Vector3 position,
            bool is3D,
            float volume,
            float pitch,
            float minDistance,
            float maxDistance)
        {
            GameObject prefab = _sfxSourcePrefab != null ? _sfxSourcePrefab : _runtimeSfxTemplate;
            if (clip == null || _sfxPool == null || prefab == null || !isActiveAndEnabled)
            {
                return;
            }

            GameObject instance = _sfxPool.Spawn(prefab, position, Quaternion.identity,
                _sfxRoot != null ? _sfxRoot : transform);
            AudioSource source = instance.GetComponent<AudioSource>();
            if (source == null)
            {
                _sfxPool.Despawn(instance);
                throw new InvalidOperationException(
                    "The SFX source prefab must have an AudioSource on its root GameObject.");
            }

            volume = Mathf.Clamp01(volume);
            source.clip = clip;
            source.loop = false;
            source.playOnAwake = false;
            source.volume = volume * _sfxVolume;
            source.pitch = pitch;
            source.spatialBlend = is3D ? 1f : 0f;

            if (is3D)
            {
                source.minDistance = Mathf.Max(0f, minDistance);
                source.maxDistance = Mathf.Max(source.minDistance, maxDistance);
            }

            source.Play();
            _activeSfx.Add((source, volume));
        }

        private void RecycleFinishedSfx()
        {
            for (int i = _activeSfx.Count - 1; i >= 0; i--)
            {
                AudioSource source = _activeSfx[i].Source;
                if (source != null && source.isPlaying)
                {
                    continue;
                }

                if (source != null)
                {
                    source.Stop();
                    source.clip = null;
                    _sfxPool.Despawn(source.gameObject);
                }

                _activeSfx.RemoveAt(i);
            }
        }

        private void UpdateBgmFade()
        {
            if (_bgmFadeMode == BgmFadeMode.None || _bgmSource == null)
            {
                return;
            }

            _fadeElapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(_fadeElapsed / _fadeDuration);
            _bgmSource.volume = Mathf.Lerp(
                _fadeStartVolume,
                _fadeTargetVolume,
                progress);

            if (progress >= 1f)
            {
                CompleteBgmFade();
            }
        }

        private void CompleteBgmFade()
        {
            BgmFadeMode completedMode = _bgmFadeMode;
            _bgmFadeMode = BgmFadeMode.None;

            if (completedMode == BgmFadeMode.FadeIn)
            {
                _bgmSource.volume = _bgmVolume;
                return;
            }

            if (completedMode == BgmFadeMode.FadeOutToStop)
            {
                StopBgmImmediately();
                return;
            }

            AudioClip nextClip = _nextBgmClip;
            float nextFadeDuration = _pendingBgmFadeDuration;
            _nextBgmClip = null;

            if (nextClip == null)
            {
                StopBgmImmediately();
                return;
            }

            StartBgmClip(nextClip, nextFadeDuration);
        }

        private void StartBgmClip(AudioClip clip, float fadeDuration)
        {
            _bgmSource.Stop();
            _bgmSource.clip = clip;
            _bgmSource.loop = true;
            _bgmSource.volume = fadeDuration > 0f ? 0f : _bgmVolume;
            _bgmSource.Play();

            if (fadeDuration > 0f)
            {
                StartFade(_bgmVolume, fadeDuration, BgmFadeMode.FadeIn);
            }
            else
            {
                _bgmFadeMode = BgmFadeMode.None;
            }
        }

        private void StartFade(float targetVolume, float duration, BgmFadeMode mode)
        {
            if (duration <= 0f)
            {
                _bgmSource.volume = targetVolume;
                _bgmFadeMode = mode;
                CompleteBgmFade();
                return;
            }

            _fadeStartVolume = _bgmSource.volume;
            _fadeTargetVolume = targetVolume;
            _fadeElapsed = 0f;
            _fadeDuration = duration;
            _bgmFadeMode = mode;
        }

        private float ResolveFadeDuration(float duration)
        {
            return duration < 0f ? _defaultBgmFadeDuration : duration;
        }

        private void StopBgmImmediately()
        {
            _bgmSource.Stop();
            _bgmSource.clip = null;
            _bgmSource.volume = 0f;
            _bgmFadeMode = BgmFadeMode.None;
            _nextBgmClip = null;
        }

        private void EnsureBgmSource()
        {
            if (_bgmSource == null)
            {
                _bgmSource = gameObject.GetComponent<AudioSource>();
                if (_bgmSource == null)
                {
                    _bgmSource = gameObject.AddComponent<AudioSource>();
                }
            }

            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;
        }

        private void SubscribeEvents()
        {
            if (_eventsSubscribed || _eventBus == null || !isActiveAndEnabled)
            {
                return;
            }

            _eventBus.Subscribe<PlaySfx2DEvent>(HandlePlaySfx2D);
            _eventBus.Subscribe<PlaySfx3DEvent>(HandlePlaySfx3D);
            _eventsSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_eventsSubscribed || _eventBus == null)
            {
                return;
            }

            _eventBus.Unsubscribe<PlaySfx2DEvent>(HandlePlaySfx2D);
            _eventBus.Unsubscribe<PlaySfx3DEvent>(HandlePlaySfx3D);
            _eventsSubscribed = false;
        }
    }
}
