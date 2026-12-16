using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class HighScoreUI : MonoBehaviour
{
    [Header("Panel + Inputs")]
    public GameObject panel;
    public TMP_InputField nameInput;
    public Button submitButton;
    public TMP_Dropdown modeDropdown;
    RunGameMode selectedMode = RunGameMode.Standard;
    RunGameMode pendingMode;

    [Header("Post-Submit Buttons")]
    public Button restartButton;
    public Button mainMenuButton;
    public Button closeButton;

    [Header("Table")]
    public RectTransform tableRoot;
    public GameObject rowPrefab; // three TMP_Text children: Rank, Name, Score

    int pendingScore = 0;
    int _highlightRankIndex = -1;
    bool _suppressRestartButton;
    ScopedMenuNavigator _navigator;

    public GameObject PanelRoot => panel ? panel : gameObject;

    [Header("Colors")]
    public Color newHighScoreColor = new Color(1f, 0.84f, 0f, 1f); // Gold
    public Color normalRowColor = Color.white;

    void Awake()
    {
        if (!panel) panel = gameObject;
        LeaderboardDropdownArt.Apply(modeDropdown);
        if (submitButton) submitButton.onClick.AddListener(Submit);
        if (modeDropdown) modeDropdown.onValueChanged.AddListener(value =>
        {
            selectedMode = (RunGameMode)Mathf.Clamp(value, 0, 2);
            _highlightRankIndex = -1;
            RefreshTable();
        });
    }

    public void TryShow(int score)
    {
        pendingScore = score;
        pendingMode = selectedMode = GameModeStore.Current;
        if (modeDropdown) modeDropdown.SetValueWithoutNotify((int)selectedMode);
        _highlightRankIndex = -1;
        RefreshTable();

        bool qualifies = HighScoreManager.IsHighScore(score, mode: pendingMode);
        ForceActivate();

        if (qualifies && TryGetSteamPlayerName(out string steamPlayerName))
            SubmitScore(steamPlayerName);
        else
        {
            SetSubmissionUIActive(qualifies); // Name submission UI
            SetPostSubmitButtonsActive(!qualifies);
        }

        SetCloseButtonActive(false);
        EnableNavigation(selectFirst: true);
    }

    void ForceActivate()
    {
        bool hasSeparatePanel = panel && panel != gameObject;
        if (hasSeparatePanel)
            panel.transform.SetAsLastSibling();
        else
            gameObject.transform.SetAsLastSibling();

        if (!UIPanelTransition.IsVisible(gameObject)) UIPanelTransition.Show(gameObject, hasSeparatePanel);
        if (panel && !UIPanelTransition.IsVisible(panel)) UIPanelTransition.Show(panel);

        var cg = (panel ? panel : gameObject).GetComponent<CanvasGroup>();
        if (cg) { cg.interactable = true; cg.blocksRaycasts = true; }
    }

    void Submit()
    {
        SubmitScore(nameInput ? nameInput.text : "Player");
    }

    void SubmitScore(string playerName)
    {
        selectedMode = pendingMode;
        if (modeDropdown) modeDropdown.SetValueWithoutNotify((int)selectedMode);
        _highlightRankIndex = HighScoreManager.Add(playerName, pendingScore, mode: pendingMode);
        RefreshTable();
        SetSubmissionUIActive(false);
        SetPostSubmitButtonsActive(true);
        EnableNavigation(selectFirst: true);
    }

    bool TryGetSteamPlayerName(out string playerName)
    {
        playerName = null;

        var steam = SteamLeaderboardService.Ensure();
        return steam && steam.TryGetLocalPlayerName(out playerName);
    }

    void SetSubmissionUIActive(bool active)
    {
        if (nameInput) nameInput.gameObject.SetActive(active);
        if (submitButton) submitButton.gameObject.SetActive(active);
    }

    void SetPostSubmitButtonsActive(bool active)
    {
        if (restartButton) restartButton.gameObject.SetActive(active && !_suppressRestartButton);
        if (mainMenuButton) mainMenuButton.gameObject.SetActive(active);
    }

    public void SetRestartButtonSuppressed(bool suppressed)
    {
        _suppressRestartButton = suppressed;

        if (restartButton && suppressed)
            restartButton.gameObject.SetActive(false);
    }

    public void Hide()
    {
        DisableNavigation();
        if (panel) UIPanelTransition.Hide(panel);
    }

    public void RefreshTable()
    {
        foreach (Transform c in tableRoot) Destroy(c.gameObject);
        var list = HighScoreManager.LoadTop(10, pad: true, mode: selectedMode);

        for (int i = 0; i < list.Count; i++)
        {
            var row = Instantiate(rowPrefab, tableRoot);
            var texts = row.GetComponentsInChildren<TMP_Text>();
            if (texts.Length >= 3)
            {
                texts[0].text = (i + 1).ToString();        // Rank
                texts[1].text = list[i].name;              // Name
                texts[2].text = list[i].score.ToString();  // Score

                bool highlight = (i == _highlightRankIndex);
                var c = highlight ? newHighScoreColor : normalRowColor;

                texts[0].color = c;
                texts[1].color = c;
                texts[2].color = c;
            }
        }
    }

    public void ShowReadOnly()
    {
        selectedMode = RunGameMode.Standard;
        _highlightRankIndex = -1;
        if (modeDropdown) modeDropdown.SetValueWithoutNotify(0);
        ForceActivate();
        RefreshTable();

        // Title menu read-only: no submit, no restart/main menu
        SetSubmissionUIActive(false);
        SetPostSubmitButtonsActive(false);
        SetCloseButtonActive(true);
        EnableNavigation(selectFirst: true);
    }

    void SetCloseButtonActive(bool active)
    {
        if (closeButton) closeButton.gameObject.SetActive(active);
    }

    void OnDisable()
    {
        DisableNavigation();
    }

    void EnableNavigation(bool selectFirst)
    {
        GameObject root = panel ? panel : gameObject;
        if (!root)
            return;

        if (!_navigator)
            _navigator = ScopedMenuNavigator.Attach(root, root);

        if (_navigator)
        {
            _navigator.enabled = true;
            _navigator.SetNavigationRoot(root, selectFirst);
        }
    }

    void DisableNavigation()
    {
        if (_navigator)
            _navigator.enabled = false;
    }
}
