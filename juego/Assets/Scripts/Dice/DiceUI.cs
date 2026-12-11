using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class DiceUI : MonoBehaviour
{
    [SerializeField]
    private DiceManager diceManager;

    [SerializeField]
    private GameObject dice1;

    [SerializeField]
    private GameObject dice2;

    private Canvas diceCanvas;
    private Dice firstDice;
    private Dice secondDice;
    private Coroutine rollRoutine;
    private Button firstButton;
    private Button secondButton;
    public Action<int> RerollRequested;

    void Awake()
    {
        diceCanvas = GetComponent<Canvas>();
        if (diceManager == null)
            diceManager = GetComponent<DiceManager>();

        firstDice = dice1 != null ? dice1.GetComponent<Dice>() : null;
        secondDice = dice2 != null ? dice2.GetComponent<Dice>() : null;
        firstButton = dice1 != null ? dice1.GetComponent<Button>() : null;
        secondButton = dice2 != null ? dice2.GetComponent<Button>() : null;
        firstButton?.onClick.AddListener(() => RerollRequested?.Invoke(0));
        secondButton?.onClick.AddListener(() => RerollRequested?.Invoke(1));
        SetButtonsInteractable(false);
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

        SetButtonsInteractable(false);

        dice1.SetActive(true);
        dice2.SetActive(true);
        float firstDuration = firstDice.PlayAnimation(roll.FirstDice);
        float secondDuration = secondDice.PlayAnimation(roll.SecondDice);
        rollRoutine = StartCoroutine(
            ShowResultAfterRoll(roll, Mathf.Max(firstDuration, secondDuration), onComplete)
        );
    }

    public void HideRoll()
    {
        SetButtonsInteractable(false);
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

    public void PlayReroll(int diceIndex, DiceRoll roll, Action<DiceRoll> onComplete)
    {
        SetButtonsInteractable(false);
        Dice dice = diceIndex == 0 ? firstDice : secondDice;
        int result = diceIndex == 0 ? roll.FirstDice : roll.SecondDice;
        rollRoutine = StartCoroutine(ShowRerollResult(dice, result, roll, onComplete));
    }

    private IEnumerator ShowRerollResult(
        Dice dice,
        int result,
        DiceRoll roll,
        Action<DiceRoll> onComplete
    )
    {
        float duration = dice.PlayAnimation(result);
        yield return null;
        yield return new WaitForSeconds(duration);
        dice.SetResult();
        rollRoutine = null;
        SetButtonsInteractable(true);
        onComplete?.Invoke(roll);
    }

    public bool IsPointerOverRerollDice(Vector2 screenPosition)
    {
        return (
                firstButton != null
                && firstButton.interactable
                && RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)dice1.transform,
                    screenPosition
                )
            )
            || (
                secondButton != null
                && secondButton.interactable
                && RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)dice2.transform,
                    screenPosition
                )
            );
    }

    private void SetButtonsInteractable(bool interactable)
    {
        if (firstButton != null)
            firstButton.interactable = interactable;
        if (secondButton != null)
            secondButton.interactable = interactable;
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

        firstDice.SetResult();
        secondDice.SetResult();
        rollRoutine = null;
        SetButtonsInteractable(true);
        onComplete?.Invoke(roll);
    }
}
