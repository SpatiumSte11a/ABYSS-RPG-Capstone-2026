using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Loops a sprite sequence on a UI Image (Animator clips target SpriteRenderer, not Image).
    [RequireComponent(typeof(Image))]
    public sealed class UISpriteAnimator : MonoBehaviour
    {
        public Sprite[] frames;
        [Min(0.1f)] public float framesPerSecond = 8f;
        public bool randomStartFrame = true;

        private Image image;
        private float time;

        private void Awake()
        {
            image = GetComponent<Image>();
            if (randomStartFrame && frames != null && frames.Length > 0)
                time = Random.Range(0, frames.Length) / framesPerSecond;
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0) return;
            time += Time.unscaledDeltaTime;
            int index = (int)(time * framesPerSecond) % frames.Length;
            if (image.sprite != frames[index]) image.sprite = frames[index];
        }
    }
}
