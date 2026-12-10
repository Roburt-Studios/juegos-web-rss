using System;
using System.Collections;
using UnityEngine;

public class DiceUI : MonoBehaviour
{
    [SerializeField]
    private DiceManager diceManager;

    [SerializeField]
    private GameObject dice1;

    [SerializeField]
    private GameObject dice2;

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
        PlayRoll(roll);
    }

    public void PlayRoll(DiceRoll roll, Action<DiceRoll> onComplete = null)
    {
        if (rollRoutine != null)
            StopCoroutine(rollRoutine);

        dice1.SetActive(true);
        dice2.SetActive(true);
        float firstDuration = firstDie.PlayAnimation(roll.FirstDie);
        float secondDuration = secondDie.PlayAnimation(roll.SecondDie);
        rollRoutine = StartCoroutine(
            ShowResultAfterRoll(roll, Mathf.Max(firstDuration, secondDuration), onComplete)
        );
    }

    public void HideRoll()
    {
        if (rollRoutine != null)
        {
            StopCoroutine(rollRoutine);
            rollRoutine = null;
        }

        if (dice1 != null)
            dice1.SetActive(false);
        if (dice2 != null)
            dice2.SetActive(false);
    }

    private IEnumerator ShowResultAfterRoll(
        DiceRoll roll,
        float duration,
        Action<DiceRoll> onComplete
    )
    {
        // El Animator procesa los triggers en su siguiente actualización.
        yield return null;
        yield return new WaitForSeconds(duration);

        firstDie.SetResult();
        secondDie.SetResult();
        rollRoutine = null;
        onComplete?.Invoke(roll);
    }
}
