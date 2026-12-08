using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Animator), typeof(Image))]
public class Dice : MonoBehaviour
{
    private const string PlayAnimationTrigger = "PlayAnimation";

    private Animator animator;
    private Image image;

    [SerializeField]
    private AnimationClip rollClip;

    private int currentResult;

    [SerializeField]
    private Sprite[] resultSprites;

    void Awake()
    {
        image = GetComponent<Image>();
        animator = GetComponent<Animator>();
    }

    /// <summary>
    /// Devuelve los segundos que tarda en hacer la animación
    /// </summary>
    public float PlayAnimation(int result)
    {
        currentResult = result;
        animator.enabled = true;
        animator.SetTrigger(PlayAnimationTrigger);
        return rollClip.length / animator.speed;
    }

    public void SetResult()
    {
        animator.enabled = false;
        image.sprite = resultSprites[currentResult - 1];
    }
}
