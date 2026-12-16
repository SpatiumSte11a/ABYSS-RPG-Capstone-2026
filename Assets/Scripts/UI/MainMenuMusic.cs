using UnityEngine;

namespace Abyss.UI
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class MainMenuMusic : MonoBehaviour
    {
        [Header("Music Settings")]
        [SerializeField, Range(0f, 1f)]
        private float baseVolume = 0.4f;

        private AudioSource musicSource;

        private void Awake()
        {
            musicSource = GetComponent<AudioSource>();

            musicSource.loop = true;
            musicSource.spatialBlend = 0f;

            ApplyVolume();
        }

        private void Update()
        {
            ApplyVolume();
        }

        private void ApplyVolume()
        {
            musicSource.volume =
                baseVolume * Mathf.Clamp01(GameSettings.MusicVolume);
        }
    }
}
