using System;
using System.Collections.Generic;
using Patterns.ServiceLocator;
using Patterns.ServiceLocator.Interfaces;
using UnityEngine;
using UnityEngine.InputSystem;

public class DialogManager : MonoBehaviour, IService
{
    [Serializable]
    private struct CharacterSpriteEntry
    {
        public string characterId;
        public Sprite sprite;
    }

    [SerializeField]
    private List<CharacterSpriteEntry> characterSprites = new();
    private readonly Dictionary<string, Sprite> charactersSpriteMap = new();
    private readonly HashSet<string> grantedItems = new();
    private readonly HashSet<string> rolledDialogs = new();
    private Dialog currentDialog;
    private CombatEncounter currentEncounter;

    [SerializeField]
    private BattleManager battleManager;
    private Dialog.Node currentNode;
    private Dialog.Option pendingRollOption;
    private Dialog.Option activeRollOption;
    private string pendingRollNextId;
    private DiceManager diceManager;
    private bool rollInProgress;
    private bool inDialog;
    private float lastAdvanceTime;
    private int lastCompletionFrame = -1;
    private const float AdvanceCooldown = 0.5f;
    private const string GiveItemTagPrefix = "darobjeto-";

    public DialogUIController uiController;
    public DialogDB dialogDB;
    public EventHandler<string> OnDialogEnd;
    public InputReader input;

    private void Awake() => RebuildCharacterSpriteMap();

    private void OnValidate() => RebuildCharacterSpriteMap();

    public void Initialize()
    {
        dialogDB = new DialogDB();
        dialogDB.Initialize();

        if (uiController == null)
            uiController = FindFirstObjectByType<DialogUIController>();

        if (uiController == null)
            Debug.LogError("DialogManager: falta DialogUIController.");
        else
        {
            uiController.Initialize(this);
            diceManager = ServiceLocator.Instance.GetComponent<DiceManager>();
            if (diceManager != null)
                diceManager.RerollRequested += RerollDice;
        }
    }

    public bool TryGetCharacterSprite(string characterId, out Sprite sprite) =>
        charactersSpriteMap.TryGetValue(characterId, out sprite);

    public bool WasRollAttempted(string dialogId) => rolledDialogs.Contains(dialogId);

    private void RebuildCharacterSpriteMap()
    {
        charactersSpriteMap.Clear();
        foreach (CharacterSpriteEntry entry in characterSprites)
        {
            if (!string.IsNullOrWhiteSpace(entry.characterId) && entry.sprite != null)
                charactersSpriteMap[entry.characterId] = entry.sprite;
        }
    }

    private void Update()
    {
        if (!inDialog || Keyboard.current == null)
            return;

        if (
            Keyboard.current.tabKey.wasPressedThisFrame
            || (
                Mouse.current != null
                && Mouse.current.leftButton.wasPressedThisFrame
                && (diceManager == null || !diceManager.IsPointerOverRerollDice(Mouse.current.position.ReadValue()))
            )
        )
            AdvanceDialog();
    }

    public bool StartDialog(string dialogId, CombatEncounter encounter = null)
    {
        if (inDialog || uiController == null || dialogDB == null)
        {
            Debug.LogError(
                $"DialogManager: no se puede iniciar {dialogId}; diálogo activo o interfaz/base de datos sin inicializar.",
                this
            );
            return false;
        }

        currentDialog = dialogDB.GetDialog(dialogId);
        if (
            currentDialog == null
            || !currentDialog.TryGetNode(currentDialog.startNodeId, out currentNode)
        )
        {
            Debug.LogError($"DialogManager: diálogo {dialogId} sin nodo inicial válido.", this);
            return false;
        }

        currentEncounter = encounter;

        CancelInvoke(nameof(RestoreGameplayControl));
        CancelInvoke(nameof(UnlockPlayer));
        input.DisableAllInput();
        inDialog = true;
        pendingRollOption = null;
        activeRollOption = null;
        pendingRollNextId = null;
        rollInProgress = false;
        lastCompletionFrame = -1;
        lastAdvanceTime = Time.time;
        ShowCurrentNode();
        return true;
    }

    public void AdvanceDialog()
    {
        if (
            !inDialog
            || currentNode == null
            || rollInProgress
            || Time.frameCount == lastCompletionFrame
        )
            return;

        if (uiController.CompleteCurrentText())
        {
            lastCompletionFrame = Time.frameCount;
            lastAdvanceTime = Time.time - AdvanceCooldown;
            return;
        }

        if (Time.time - lastAdvanceTime < AdvanceCooldown)
            return;

        lastAdvanceTime = Time.time;
        if (pendingRollNextId != null)
        {
            string nextId = pendingRollNextId;
            pendingRollNextId = null;
            GoToNode(nextId);
            return;
        }

        if (currentNode.isChoice)
            return;

        if (string.Equals(currentNode.tag, "combate", StringComparison.OrdinalIgnoreCase))
        {
            CombatEncounter encounter = currentEncounter;
            FinishDialog(false);
            if (battleManager == null || !battleManager.BeginEncounter(encounter))
            {
                Debug.LogError("DialogManager: combate sin encuentro configurado.", this);
                input.EnableGameplayInput();
            }
            return;
        }

        if (
            !string.IsNullOrWhiteSpace(currentNode.tag)
            && currentNode.tag.StartsWith(GiveItemTagPrefix, StringComparison.OrdinalIgnoreCase)
        )
        {
            string grantId = currentDialog.id + "/" + currentNode.id;
            if (
                !grantedItems.Contains(grantId)
                && GiveItem(currentNode.tag.Substring(GiveItemTagPrefix.Length))
            )
                grantedItems.Add(grantId);
        }

        GoToNode(currentNode.nextId);
    }

    private bool GiveItem(string itemName)
    {
        if (string.IsNullOrWhiteSpace(itemName))
        {
            Debug.LogWarning(
                $"El dialogo  {currentDialog.id} no tiene etiqueta darobjeto con un objeto."
            );
            return false;
        }

        InventoryItem item = Resources.Load<InventoryItem>($"InventoryItems/{itemName.Trim()}");
        if (item == null)
        {
            Debug.LogWarning($"Objeto {itemName} no extiste");
            return false;
        }

        if (!ServiceLocator.Instance.GetService<InventoryService>().Add(item))
        {
            Debug.LogWarning($"Inventario lleno, el dialogo no pudo entregar {item.displayName}.");
            return false;
        }

        Debug.Log($"Diálogo {currentDialog.id}: recibido {item.displayName}.");
        return true;
    }

    public void SelectChoice(int index)
    {
        if (
            !inDialog
            || currentNode == null
            || !currentNode.isChoice
            || rollInProgress
            || index < 0
            || index >= currentNode.options.Count
            || Time.frameCount == lastCompletionFrame
        )
            return;

        if (uiController.CompleteCurrentText())
        {
            lastCompletionFrame = Time.frameCount;
            return;
        }

        Dialog.Option option = currentNode.options[index];
        lastAdvanceTime = Time.time;
        if (option.difficulty > 0)
        {
            pendingRollOption = option;
            diceManager?.HideRoll();
            uiController.ShowRollPrompt(option.difficulty);
        }
        else
        {
            GoToNode(option.nextId);
        }
    }

    public void RollForChoice()
    {
        if (!inDialog || pendingRollOption == null || rollInProgress)
            return;

        if (diceManager == null)
            diceManager = ServiceLocator.Instance.GetComponent<DiceManager>();
        if (diceManager == null)
        {
            Debug.LogError("DialogManager: No encontrado Dice Manager en el SL.", this);
            return;
        }

        activeRollOption = pendingRollOption;
        pendingRollOption = null;
        rollInProgress = true;
        uiController.ShowRolling();
        rolledDialogs.Add(currentDialog.id);
        lastCompletionFrame = Time.frameCount;
        lastAdvanceTime = Time.time;
        diceManager.DiceRollRender(true, CompleteRoll);
    }

    public void RerollDice(int diceIndex)
    {
        if (
            !inDialog
            || activeRollOption == null
            || rollInProgress
            || (diceIndex != 0 && diceIndex != 1)
        )
            return;

        BattleUnit player = battleManager.party[0];
        if (player == null || !player.IsAlive)
            return;
        if (diceIndex == 0)
        {
            if (player.currentHP < 20)
                return;
            player.currentHP -= 20;
        }
        else if (!player.SpendMana(20))
            return;

        rollInProgress = true;
        uiController.ShowRolling();
        diceManager.RerollDiceRender(diceIndex, true, CompleteRoll);
    }

    private void CompleteRoll(DiceRoll roll)
    {
        if (!inDialog || activeRollOption == null)
            return;

        bool success = roll.Total >= activeRollOption.difficulty;
        pendingRollNextId = success ? activeRollOption.nextId : activeRollOption.failureNextId;
        rollInProgress = false;
        lastCompletionFrame = Time.frameCount;
        lastAdvanceTime = Time.time;
        uiController.ShowRollResult(roll, activeRollOption.difficulty, success);
    }

    private void GoToNode(string nodeId)
    {
        activeRollOption = null;
        if (string.IsNullOrEmpty(nodeId))
        {
            EndDialog();
            return;
        }

        if (!currentDialog.TryGetNode(nodeId, out currentNode))
        {
            Debug.LogError($"Diálogo {currentDialog.id}: nodo {nodeId} no encontrado.");
            EndDialog();
            return;
        }

        ShowCurrentNode();
    }

    private void ShowCurrentNode()
    {
        charactersSpriteMap.TryGetValue(currentNode.characterId, out Sprite sprite);
        diceManager?.HideRoll();
        uiController.ShowNode(currentNode, sprite);
    }

    public void EndDialog()
    {
        FinishDialog(true);
    }

    private void FinishDialog(bool restoreInput)
    {
        if (!inDialog)
            return;

        string finishedDialogId = currentDialog.id;
        inDialog = false;
        currentNode = null;
        currentDialog = null;
        currentEncounter = null;
        pendingRollOption = null;
        activeRollOption = null;
        pendingRollNextId = null;
        rollInProgress = false;
        diceManager?.HideRoll();
        uiController.HideUI();
        if (restoreInput)
            Invoke(nameof(RestoreGameplayControl), 0.1f);
        OnDialogEnd?.Invoke(this, finishedDialogId);
    }

    private void RestoreGameplayControl() => Invoke(nameof(UnlockPlayer), 0.5f);

    private void UnlockPlayer() => input.EnableGameplayInput();

    public bool IsInDialog() => inDialog;
}
