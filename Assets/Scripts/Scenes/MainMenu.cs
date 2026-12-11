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

    private void Start()
    {
        loadButton = transform.Find("FramePanel/MenuPanel/LoadGameButton").GetComponent<Button>();
        loadHint = transform.Find("FramePanel/LoadAvailability")?.GetComponent<TMP_Text>();
        loadButton.onClick.AddListener(LoadSavedGame);
        RefreshLoadButton();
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
