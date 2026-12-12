using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private string nextScene = "SelectNation";
    public const string GameTitle = "Beyond the Last Chart";

    private Button loadButton;
    private TMP_Text loadHint;
    private MainMenuOptions options;

    private void Start()
    {
        loadButton = transform.Find("FramePanel/MenuPanel/LoadGameButton").GetComponent<Button>();
        loadHint = transform.Find("FramePanel/LoadAvailability")?.GetComponent<TMP_Text>();
        loadButton.onClick.AddListener(LoadSavedGame);
        RefreshLoadButton();
        ConfigureOptions();
        Transform frame = transform.Find("FramePanel");
        MenuControls.StyleButton(frame.Find("MenuPanel/NewGameButton").GetComponent<Button>(), primary: true);
        MenuControls.StyleButton(loadButton);
        MenuControls.StyleButton(frame.Find("MenuPanel/OptionButton").GetComponent<Button>());
        MenuControls.StyleButton(frame.Find("ExitButton").GetComponent<Button>());
        if (loadHint != null) MenuControls.Fit(loadHint, 16, 20, MenuControls.Cream);
    }

    private void Update() => options?.HandleInput();

    private void ConfigureOptions()
    {
        RectTransform frame = (RectTransform)transform.Find("FramePanel");
        Button button = frame.Find("MenuPanel/OptionButton").GetComponent<Button>();
        RectTransform rect = (RectTransform)button.transform;
        RectTransform loadRect = (RectTransform)loadButton.transform;
        rect.anchorMin = loadRect.anchorMin;
        rect.anchorMax = loadRect.anchorMax;
        rect.pivot = loadRect.pivot;
        rect.anchoredPosition = new Vector2(-630, -160);
        rect.sizeDelta = loadRect.sizeDelta;
        TMP_Text title = button.GetComponentInChildren<TMP_Text>(true);
        if (title != null && loadButton.GetComponentInChildren<TMP_Text>() is TMP_Text sample)
        {
            title.text = "Options";
            title.font = sample.font;
            title.fontSize = sample.fontSize;
            title.fontStyle = sample.fontStyle;
            title.characterSpacing = sample.characterSpacing;
        }
        ((RectTransform)frame.Find("MenuPanel/NewGameButton")).anchoredPosition = new Vector2(-630, 35);
        loadRect.anchoredPosition = new Vector2(-630, -47);
        if (loadHint != null) loadHint.rectTransform.anchoredPosition = new Vector2(-630, -101);
        ((RectTransform)frame.Find("ExitButton")).anchoredPosition = new Vector2(-630, -241);
        button.gameObject.SetActive(true);
        button.interactable = true;
        options = new MainMenuOptions(transform, frame, button);
    }

    private void RefreshLoadButton()
    {
        CampaignSave save = CampaignStorage.Find(out bool backup);
        loadButton.interactable = save != null;
        if (loadHint == null) return;
        if (save != null)
            loadHint.text = backup ? $"Backup save · Turn {save.turn}" : $"Saved game · Turn {save.turn}";
        else
            loadHint.text = CampaignStorage.SaveFileExists ? "Save could not be read" : "No saved game";
    }

    public void LoadSavedGame()
    {
        CampaignSave save = CampaignStorage.Find(out _);
        if (save == null)
        {
            RefreshLoadButton();
            return;
        }
        CampaignStorage.QueueLoad(save);
        SceneManager.LoadScene("Map01");
    }

    public void LoadNextScene()
    {
        CampaignStorage.QueueLoad(null);
        Settings.ResetForNewGame();
        SceneManager.LoadScene(nextScene);
    }

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
