using UnityEngine;

namespace Arena.Presentation
{
    public sealed class AudioManager : MonoBehaviour
    {
        private const int VoiceCap = 8;

        private AudioSource[] _sources;
        private AudioClip[] _clips;
        private int _nextSource;

        public static AudioManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _sources = new AudioSource[VoiceCap];
            for (int i = 0; i < VoiceCap; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sources[i] = src;
            }

            _clips = ProceduralSfxBank.CreateAllClips();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static void Play(SfxGroup group, float volumeScale = 1f)
        {
            if (Instance == null) return;
            Instance.PlayInternal(group, volumeScale);
        }

        private void PlayInternal(SfxGroup group, float volumeScale)
        {
            float master = SaveSettingsService.Current != null ? SaveSettingsService.Current.SfxVolume : 0.8f;
            if (master <= 0.001f || _clips == null) return;

            int idx = (int)group;
            if (idx < 0 || idx >= _clips.Length || _clips[idx] == null) return;

            AudioSource src = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % _sources.Length;
            src.volume = Mathf.Clamp01(master * volumeScale);
            src.PlayOneShot(_clips[idx]);
        }
    }
}
