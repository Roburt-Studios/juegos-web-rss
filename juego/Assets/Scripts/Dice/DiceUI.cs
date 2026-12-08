using System.Collections;
using TMPro;
using UnityEngine;

public class DiceUI : MonoBehaviour
{
    [SerializeField]
    private DiceManager diceManager;

    [SerializeField]
    private GameObject dice1;

    [SerializeField]
    private GameObject dice2;

    [SerializeField]
    private TMP_Text scoreText;

    private Canvas diceCanvas;
    private Dice firstDie;
    private Dice secondDie;
    private Coroutine rollRoutine;

    void Awake()
    {
        diceCanvas = GetComponent<Canvas>();
        if (diceManager == null)
            diceManager = GetComponent<DiceManager>();

        firstDie = dice1 != null ? dice1.GetComponent<Dice>() : null;
        secondDie = dice2 != null ? dice2.GetComponent<Dice>() : null;

        if (scoreText != null)
            scoreText.text = string.Empty;
    }

    private void OnEnable()
    {
        if (diceManager != null)
            diceManager.Rolled += ShowRoll;
    }

    private void OnDisable()
    {
        if (diceManager != null)
            diceManager.Rolled -= ShowRoll;

        if (rollRoutine != null)
        {
            StopCoroutine(rollRoutine);
            rollRoutine = null;
        }
    }

    private void ShowRoll(object sender, DiceRoll roll)
    {
        RenderRoll(roll);
    }

    private void RenderRoll(DiceRoll roll)
    {
        if (firstDie == null || secondDie == null || scoreText == null)
        {
            Debug.LogError("DiceUI: asigna ambos dados y el texto del resultado en el Inspector.", this);
            return;
        }

        if (rollRoutine != null)
            StopCoroutine(rollRoutine);

        scoreText.text = string.Empty;
        float firstDuration = firstDie.PlayAnimation(roll.FirstDie);
        float secondDuration = secondDie.PlayAnimation(roll.SecondDie);
        rollRoutine = StartCoroutine(ShowResultAfterRoll(roll, Mathf.Max(firstDuration, secondDuration)));
    }

    private IEnumerator ShowResultAfterRoll(DiceRoll roll, float duration)
    {
        // El Animator procesa los triggers en su siguiente actualización.
        yield return null;
        yield return new WaitForSeconds(duration);

        firstDie.SetResult();
        secondDie.SetResult();
        scoreText.text = "Score: " + roll.Total;
        rollRoutine = null;
    }
}
