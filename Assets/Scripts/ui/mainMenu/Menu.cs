using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class Menu : MonoBehaviour {
    private static readonly int StandUp = Animator.StringToHash("Stand Up");
    private static readonly int SitDown = Animator.StringToHash("Sit Down");

    [Header("States")]
    [SerializeField] private GameObject mainState;

    [SerializeField] private GameObject lobbyState;
    [SerializeField] private GameObject findLobbyState;
    [SerializeField] private GameObject runeCraftState;
    [SerializeField] private GameObject settingsState;
    [SerializeField] private GameObject creditsState;

    [Header("GUI")]
    [SerializeField] private LobbyMembers lobbyMembers;

    [SerializeField] private Button buttonSettings;
    [SerializeField] private Button buttonRuneCraft;
    [SerializeField] private Button buttonCredits;

    [Header("Character")]
    [SerializeField] private Transform avatarRoot;

    [Header("Camera")]
    [SerializeField] private Transform cameraRoot;

    [SerializeField] private Transform cameraSit;
    [SerializeField] private Transform cameraStand;
    [SerializeField] private Transform cameraUp;
    [SerializeField] private float cameraDuration = 50f;

    [Header("Rune craft")]
    [SerializeField] private CanvasGroup runeCraftGroup;

    [Tooltip("Какую долю пути должна пройти камера, чтобы экран рун стал непрозрачным или погас")]
    [SerializeField] [Range(0.05f, 1f)] private float runeCraftFadePath = 0.7f;

    private State _state;
    private Transform _cameraTarget;
    private float _cameraElapsed;
    private RuneCraftUiController _runeCraft;
    private bool _runeCraftOpen;
    private float _runeCraftFadeFrom;
    /** Какая доля пути осталась камере с открытия или закрытия экрана рун */
    private float _runeCraftPathLeft;

    /** Редактор рун открыт поверх лобби */
    public bool LoadoutOpen => _state == State.RuneCraft && Ctx.LobbyState == LobbyManager.PlayerState.InLobby;

    private enum State {
        Main,
        Lobby,
        FindLobby,
        RuneCraft,
        Settings,
        Credits
    }

    public void BackToMain() {
        _state = State.Main;
        _cameraElapsed = 0f;
    }

    public void OpenRuneCraft() {
        // Кнопка в лобби остается под экраном рун, повторное нажатие не должно сбить камеру
        if (_state == State.RuneCraft) return;
        _state = State.RuneCraft;
        _cameraElapsed = 0f;
    }

    public void OpenFindLobby() {
        _state = State.FindLobby;
        _cameraElapsed = 0f;
    }

    private void CloseRuneCraft() {
        // Состояние меняется сразу, а экран гаснет вместе с камерой: второй щелчок не должен увести из лобби
        if (_state != State.RuneCraft) return;
        _state = LoadoutOpen ? State.Lobby : State.Main;
        _cameraElapsed = 0f;
    }

    private void Awake() {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        buttonRuneCraft.onClick.AddListener(OpenRuneCraft);
        _runeCraft = runeCraftState.GetComponentInChildren<RuneCraftUiController>(true);
        _runeCraft.CloseClicked += CloseRuneCraft;
        runeCraftGroup.alpha = 0f;
        buttonSettings.onClick.AddListener(() => {
            _state = State.Settings;
            _cameraElapsed = 0f;
        });
        buttonCredits.onClick.AddListener(() => {
            _state = State.Credits;
            _cameraElapsed = 0f;
        });
        _cameraTarget = cameraSit;
    }

    private void Update() {
        if (Input.GetKeyDown(KeyCode.Escape) &&
            (_state == State.Settings || _state == State.Credits || _state == State.FindLobby)) {
            BackToMain();
        }

        if (Input.GetKeyDown(KeyCode.Escape) && _state == State.RuneCraft &&
            !runeCraftState.GetComponentInChildren<RuneCraftUiController>().OnBackClicked()) {
            CloseRuneCraft();
        }

        UpdateCamera();
    }

    private void FixedUpdate() {
        mainState.SetActive(_state == State.Main);
        // Лобби под редактором рун работает дальше: иначе хост, вернувшись, заново раздал бы команды
        lobbyState.SetActive(_state == State.Lobby || LoadoutOpen);
        findLobbyState.SetActive(_state == State.FindLobby);
        runeCraftState.SetActive(_state == State.RuneCraft || runeCraftGroup.alpha > 0f);
        settingsState.SetActive(_state == State.Settings);
        creditsState.SetActive(_state == State.Credits);
    }

    private void OnEnable() {
        if (Ctx.Lobby == null) return;
        Ctx.Lobby.OnStateChanged += OnStateChanged;
        OnStateChanged(Ctx.LobbyState);
    }

    private void OnDisable() {
        if (Ctx.Lobby != null)
            Ctx.Lobby.OnStateChanged -= OnStateChanged;
    }

    private void OnStateChanged(LobbyManager.PlayerState state) {
        var newValue = state == LobbyManager.PlayerState.InLobby || state == LobbyManager.PlayerState.InGame;
        if (newValue && _state != State.Lobby) {
            StartCoroutine(UpdateAvatar(true));
            _state = State.Lobby;
            _cameraElapsed = 0f;
        }

        if (!newValue && _state == State.Lobby) {
            StartCoroutine(UpdateAvatar(false));
            _state = State.Main;
            _cameraElapsed = 0f;
        }

        // Лобби закрылось, пока игрок собирал руны: редактор остается открытым, а маг садится
        if (!newValue && _state == State.RuneCraft)
            StartCoroutine(UpdateAvatar(false));

        lobbyMembers.RequestUpdate();
    }

    private void UpdateCamera() {
        switch (_state) {
            case State.Main:
                _cameraTarget = cameraSit;
                break;
            case State.Lobby:
                _cameraTarget = cameraStand;
                break;
            default:
                _cameraTarget = cameraUp;
                break;
        }

        var step = Mathf.Clamp01(_cameraElapsed / cameraDuration);
        cameraRoot.position = Vector3.Lerp(cameraRoot.position, _cameraTarget.position, step);
        cameraRoot.rotation = Quaternion.Lerp(cameraRoot.rotation, _cameraTarget.rotation, step);
        _cameraElapsed += Time.deltaTime;

        UpdateRuneCraftFade(step);
    }

    /** Экран рун проявляется и гаснет вместе с движением камеры */
    private void UpdateRuneCraftFade(float cameraStep) {
        var open = _state == State.RuneCraft;
        if (_runeCraftOpen != open) {
            _runeCraftOpen = open;
            _runeCraftPathLeft = 1f;
            // Экран могли закрыть, пока он еще проявлялся, и наоборот
            _runeCraftFadeFrom = runeCraftGroup.alpha;
            // Меню под гаснущим экраном уже доступно
            runeCraftGroup.blocksRaycasts = open;
            if (open)
                _runeCraft.enabled = true;
            else
                _runeCraft.StopInput();
        }

        _runeCraftPathLeft *= 1f - cameraStep;
        runeCraftGroup.alpha =
            Mathf.Lerp(_runeCraftFadeFrom, open ? 1f : 0f, (1f - _runeCraftPathLeft) / runeCraftFadePath);
    }

    private IEnumerator UpdateAvatar(bool up) {
        Animator animator = null;
        yield return new WaitUntil(() => {
            animator = avatarRoot.GetComponentInChildren<Animator>();
            return animator != null;
        });

        animator.SetTrigger(up ? StandUp : SitDown);
    }
}