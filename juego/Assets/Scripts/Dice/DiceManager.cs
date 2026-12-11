using System;
using Patterns.ServiceLocator;
using Patterns.ServiceLocator.Interfaces;
using UnityEngine;

public class DiceManager : MonoBehaviour, IService
{
    public event EventHandler<DiceRoll> Rolled;
    public event Action<int> RerollRequested;

    PlayerClassManager manager;

    public DiceUI DiceUI;

    void Awake()
    {
        if (ServiceLocator.Instance != null)
            manager = ServiceLocator.Instance.GetService<PlayerClassManager>();
        if (DiceUI != null)
            DiceUI.RerollRequested = diceIndex => RerollRequested?.Invoke(diceIndex);
    }

    public void Initialize() { }

    public DiceRoll LastRoll { get; private set; }

    /// <summary>
    /// Lanza dos dados de seis caras y notifica a quien quiera mostrar o usar
    /// el resultado. Esta clase no conoce ningún elemento de interfaz.
    /// </summary>
    public DiceRoll Roll(bool applyCharisma)
    {
        if (applyCharisma && manager == null && ServiceLocator.Instance != null)
            manager = ServiceLocator.Instance.GetService<PlayerClassManager>();

        int charisma =
            applyCharisma && manager != null
                ? PlayerDataFactory.GetData(manager.characterClass).Charisma
                : 0;

        int firstNum = MayIncreaseWithCharisma(charisma);
        int secondNum = MayIncreaseWithCharisma(charisma);

        LastRoll = new DiceRoll(firstNum, secondNum);
        Rolled?.Invoke(this, LastRoll);

        return LastRoll;
    }

    public DiceRoll DiceRollRender(bool applyCharisma, Action<DiceRoll> onComplete = null)
    {
        DiceRoll roll = Roll(applyCharisma);

        DiceUI.PlayRoll(roll, onComplete);

        return roll;
    }

    public DiceRoll RerollDice(int diceIndex, bool applyCharisma)
    {
        if (applyCharisma && manager == null && ServiceLocator.Instance != null)
            manager = ServiceLocator.Instance.GetService<PlayerClassManager>();

        int charisma =
            applyCharisma && manager != null
                ? PlayerDataFactory.GetData(manager.characterClass).Charisma
                : 0;
        int result = MayIncreaseWithCharisma(charisma);
        LastRoll =
            diceIndex == 0
                ? new DiceRoll(result, LastRoll.SecondDice)
                : new DiceRoll(LastRoll.FirstDice, result);
        return LastRoll;
    }

    public void RerollDiceRender(int diceIndex, bool applyCharisma, Action<DiceRoll> onComplete)
    {
        DiceRoll roll = RerollDice(diceIndex, applyCharisma);
        DiceUI.PlayReroll(diceIndex, roll, onComplete);
    }

    public void HideRoll() => DiceUI?.HideRoll();

    public bool IsPointerOverRerollDice(Vector2 screenPosition) =>
        DiceUI != null && DiceUI.IsPointerOverRerollDice(screenPosition);

    //Hay reroll según lo alto que sea el carisma, a más alto más probabilidad de hacer reroll, pero ello no implica sacar
    //siempre un mejor resultado, solo uno que no sea peor
    public int MayIncreaseWithCharisma(int charisma)
    {
        int result = UnityEngine.Random.Range(1, 7);

        float prob = Mathf.Clamp01(charisma / 100f);

        if (UnityEngine.Random.value < prob)
        {
            result = Mathf.Max(result, UnityEngine.Random.Range(1, 7));
        }

        return result;
    }

    // Se mantiene para los botones ya configurados en escenas antiguas.
    public void RollDices(bool applyCharisma)
    {
        Roll(applyCharisma);
    }
}

public readonly struct DiceRoll
{
    public int FirstDice { get; }
    public int SecondDice { get; }
    public int Total => FirstDice + SecondDice;

    public DiceRoll(int firstDice, int secondDice)
    {
        FirstDice = firstDice;
        SecondDice = secondDice;
    }
}
