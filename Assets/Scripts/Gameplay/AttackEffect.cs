using UnityEngine;

public class AttackEffect : MonoBehaviour
{
    private Animator animator;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    private void Start()
    {
        float duration = 0.4f;

        if (animator != null &&
            animator.runtimeAnimatorController != null)
        {
            AnimationClip[] clips =
                animator.runtimeAnimatorController.animationClips;

            if (clips.Length > 0)
                duration = clips[0].length;
        }

        Destroy(gameObject, duration);
    }
}