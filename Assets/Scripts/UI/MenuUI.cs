using System;
using UnityEngine;
using UnityEngine.UIElements;
using FMODUnity;
using Luma.QuipService;

public class MenuUI : MonoBehaviour
{
    // DONT DO IT THIS WAY
    [SerializeField] private SwitchScene switchScene;

    [SerializeField] private UIDocument _standardUI;
    [SerializeField] private UIDocument _menuUI;
    [SerializeField] private UIDocument _chrEditUI;
    [SerializeField] private VisualTreeAsset _quipLayout;
    [SerializeField] private VisualTreeAsset _emojiLayout;
    private QuipMenuUI _quipUI;

    [SerializeField] private GuideDogBehaviour _dog;

    Player _localPlr;

    [SerializeField] private EventReference _click;

    [SerializeField] private EventReference _confirm;

    //bools for what UIDocument is currently active
    private bool _standardActive;
    private bool _menuActive;
    private bool _charEditActive;

    // Where the Done button in the avatar editor sends you: back to walking if you came from the
    // world (e.g. the mirror in your room), back to the menu if you came from the menu.
    private PlayerStates _lastState = PlayerStates.StandardState;
    private PlayerStates _charEditReturnState = PlayerStates.MenuState;

    // The state manager we subscribed to, so we can unsubscribe when this scene unloads.
    private PlayerStateManager _stateManager;
    [SerializeField] private FloatingJoystick _joystick;

    private void Awake()
    {
        // Named method instead of a lambda: PlayerService.OnPlayerRegistered is static and outlives
        // this scene, so we must remove ourselves from it in OnDestroy.
        PlayerService.OnPlayerRegistered += HandlePlayerRegistered;
    }

    private void OnDestroy()
    {
        if (_quipUI != null) _quipUI.BackRequested -= ReturnFromQuips;
        PlayerService.OnPlayerRegistered -= HandlePlayerRegistered;

        if (!ReferenceEquals(_stateManager, null))
            _stateManager.OnStateChanged -= HandleStateChanged;

        _stateManager = null;
        _localPlr = null;
    }

    private void HandlePlayerRegistered(Player plr, bool isLocalPlayer)
    {
        Debug.Log("[MenuUI] subscribing to player registered");
        if (!isLocalPlayer || plr == null)
            return;

        if (!ReferenceEquals(_stateManager, null))
            _stateManager.OnStateChanged -= HandleStateChanged;

        _localPlr = plr;
        _stateManager = plr.StateManager;
        _stateManager.OnStateChanged += HandleStateChanged;
    }

    void Start()
    {
        _standardUI.rootVisualElement.style.display = DisplayStyle.None;
        _menuUI.rootVisualElement.style.display = DisplayStyle.None;
        _chrEditUI.rootVisualElement.style.display = DisplayStyle.None;

        Debug.Log("[MenuUI] executing start");
    }

    private void HandleStateChanged(PlayerStates states)
    {
        if (_quipUI != null && _quipUI.IsVisible) _quipUI.Hide();
        var standardRoot = _standardUI.rootVisualElement;
        var menuRoot = _menuUI.rootVisualElement;
        var chrEditRoot = _chrEditUI.rootVisualElement;
        var quipButton = standardRoot.Q<Button>("quip-btn");
        if (quipButton != null)
            quipButton.style.display = states == PlayerStates.HouseEditState
                ? DisplayStyle.None : DisplayStyle.Flex;
        switch (states)
        {
            case PlayerStates.StandardState:
                if (!_standardActive) ShowUI();
                if (_menuActive) MenuHideUI();
                if (_charEditActive) CharacterEditHideUI();
                break;
            case PlayerStates.MenuState:
                if (_standardActive) HideUI();
                if (!_menuActive) MenuShowUI();
                if (_charEditActive) CharacterEditHideUI();
                break;
            case PlayerStates.CharacterEditState:
                if (_standardActive) HideUI();
                if (_menuActive) MenuHideUI();
                if (!_charEditActive)
                {
                    _charEditReturnState = _lastState == PlayerStates.StandardState
                        ? PlayerStates.StandardState
                        : PlayerStates.MenuState;
                    CharacterEditShowUI();
                }
                break;
            case PlayerStates.DialogueState:

                break;
            case PlayerStates.CutsceneState:

                break;
            default:
                break;

        }

        _lastState = states;

        if (states == PlayerStates.MenuState)
        {

        }
        else
        {

        }
    }

    void Update()
    {

    }

    private void ShowUI()
    {
        _standardActive = true;
        if (_joystick != null) _joystick.EnableJoystick();
        if (_standardUI == null) return;
        var root = _standardUI.rootVisualElement;
        root.style.display = DisplayStyle.Flex;

        var menuBTN = root.Q<Button>("menu-btn");
        var skateboardBTN = root.Q<Button>("SkateboardButton");

        menuBTN.clicked += ChangeToMenuState;
        var quips = root.Q<Button>("quip-btn");
        if (quips != null)
        {
            // Leave room above the house's furniture-edit button without moving the world HUD.
            if (FindAnyObjectByType<HouseUIController>() != null)
                quips.style.bottom = 300;
            quips.clicked += ShowQuips;
        }
        skateboardBTN.clicked += _localPlr.GetComponent<WorldMovement>().ToggleSkateBoard;
    }

    private void HideUI()
    {
        _standardActive = false;
        if (_joystick != null) _joystick.DisableJoystick();
        if (_standardUI == null) return;
        var root = _standardUI.rootVisualElement;
        var skateboardBTN = root.Q<Button>("SkateboardButton");

        root.Q<Button>("menu-btn").clicked -= ChangeToMenuState;
        var quips = root.Q<Button>("quip-btn");
        if (quips != null) quips.clicked -= ShowQuips;
        skateboardBTN.clicked -= _localPlr.GetComponent<WorldMovement>().ToggleSkateBoard;

        root.style.display = DisplayStyle.None;
    }

    private void MenuShowUI()
    {
        _menuActive = true;
        if (_menuUI == null) return;
        var root = _menuUI.rootVisualElement;
        root.style.display = DisplayStyle.Flex;

        var back = root.Q<Button>("back-btn");
        var prof = root.Q<Button>("profile-btn");
        var audio = root.Q<Button>("audio-btn");
        var charedit = root.Q<Button>("chr-btn");

        charedit.clicked += ChangeToCharacterEditState;
        back.clicked += ChangeToStandardState;
        root.Q<Button>("reset-btn").clicked += ResetTestData;
        root.Q<Label>("reset-status").style.display = DisplayStyle.None;

        // currently hijacking audio button for testing, change this!
        audio.clicked += SwitchToHouseScene;

        //PlayerStateMachine.Instance.ChangeState(PlayerStateMachine.Instance.GetState<MenuPlayerState>());

        //PlayClick();
    }

    private void MenuHideUI()
    {
        _menuActive = false;
        if (_menuUI == null) return;
        var root = _menuUI.rootVisualElement;

        root.Q<Button>("back-btn").clicked -= ChangeToStandardState;
        root.Q<Button>("reset-btn").clicked -= ResetTestData;
        //root.Q<Button>("profile-btn").clicked -= ;
        root.Q<Button>("audio-btn").clicked -= SwitchToHouseScene;
        root.Q<Button>("chr-btn").clicked -= ChangeToCharacterEditState;

        root.style.display = DisplayStyle.None;

        //PlayerStateMachine.Instance.ChangeState(PlayerStateMachine.Instance.GetState<StandardPlayerState>());

        //PlayClick();
    }

    private void ShowQuips()
    {
        if (_quipUI == null)
        {
            _quipUI = QuipMenuUI.Create(transform, _standardUI, _quipLayout, _emojiLayout);
            if (_quipUI == null) return;
            _quipUI.BackRequested += ReturnFromQuips;
        }

        HideUI();
        _quipUI.Show();
    }

    private void ResetTestData()
    {
        var status = _menuUI.rootVisualElement.Q<Label>("reset-status");
        var reset = Resources.Load<Luma.Testing.RuntimeDataReset>("RuntimeDataReset");
        status.text = reset != null && reset.ResetAll()
            ? "Testdata gereset."
            : "Reset niet beschikbaar: configuratie ontbreekt.";
        status.style.display = DisplayStyle.Flex;
    }

    private void ReturnFromQuips()
    {
        _quipUI.Hide();
        ShowUI();
    }

    private void CharacterEditShowUI()
    {
        if (_charEditActive)
            return;

        //MenuHideUI();
        _charEditActive = true;

        var root = _chrEditUI.rootVisualElement;
        root.style.display = DisplayStyle.Flex;

        var done = root.Q<Button>("done-btn");

        done.clicked += LeaveCharacterEdit;

        //PlayerStateMachine.Instance.ChangeState(PlayerStateMachine.Instance.GetState<MenuPlayerState>());

        //PlayClick();

        if (_dog) _dog.enabled = false;
    }

    private void CharacterEditHideUI()
    {
        _charEditActive = false;

        var root = _chrEditUI.rootVisualElement;

        root.Q<Button>("done-btn").clicked -= LeaveCharacterEdit;

        root.style.display = DisplayStyle.None;

        //PlayConfirm();

        if (_dog) _dog.enabled = true;
    }

    private void ChangeToStandardState()
    {
        ChangePlayerState(PlayerStates.StandardState);
    }

    private void ChangeToMenuState()
    {
        ChangePlayerState(PlayerStates.MenuState);
    }

    private void LeaveCharacterEdit()
    {
        ChangePlayerState(_charEditReturnState);
    }

    private void ChangeToCharacterEditState()
    {
        ChangePlayerState(PlayerStates.CharacterEditState);
    }

    private void SwitchToHouseScene()
    {
        if (switchScene)
            switchScene.DoSwitchScene();
        else
        {
            GameObject.Find("SwitchScene").GetComponent<SwitchScene>().DoSwitchScene();
        }
    }

    private void ChangePlayerState(PlayerStates newState)
    {
        PlayerService.Instance.LocalPlayer.StateManager.ChangePlayerState(newState);
    }

    private void PlayClick() => RuntimeManager.PlayOneShot(_click);
    private void PlayConfirm() => RuntimeManager.PlayOneShot(_confirm);
}
