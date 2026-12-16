using System.Collections;
using UnityEngine;

// 운석이 나오는 공중 마법진. 열림 -> 유지 -> 운석 통과 후 닫힘, 피해나 턴은 처리하지 않는다.
public sealed class MeteorPortalView : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite[] frames = System.Array.Empty<Sprite>();
    [SerializeField, Min(1)] private float framesPerSecond = 16;
    [SerializeField, Min(0)] private float exitDelay = .15f;
    private bool released;
    public bool IsOpen { get; private set; }

    private IEnumerator Start()
    {
        if (visual == null || frames.Length < 8)
        {
            IsOpen = true;
            Destroy(gameObject);
            yield break;
        }
        var frameTime = new WaitForSeconds(1f / framesPerSecond);
        for (int i = 0; i <= 4; i++)
        {
            visual.sprite = frames[i];
            yield return frameTime;
        }
        IsOpen = true;
        int idle = 0;
        while (!released)
        {
            visual.sprite = frames[4 + idle++ % 2];
            yield return frameTime;
        }
        yield return new WaitForSeconds(exitDelay);
        for (int i = 6; i < 8; i++)
        {
            visual.sprite = frames[i];
            yield return frameTime;
        }
        Destroy(gameObject);
    }

    public void Release() => released = true;
}
