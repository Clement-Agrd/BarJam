using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private AudioClip playClick;
    [SerializeField] private GameObject mainMenu;
    [SerializeField] private GameObject howToPlay;
    private bool loading;

    public void Play()
    {
        if (loading) return;
        loading = true;
        StartCoroutine(LoadGame());
    }

    private IEnumerator LoadGame()
    {
        if (playClick != null)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.PlayOneShot(playClick, 0.65f);
            yield return new WaitForSecondsRealtime(Mathf.Min(playClick.length, 0.25f));
        }
        yield return SceneManager.LoadSceneAsync("BarJam_Salle");
    }

    public void HowToPlay()
    {
        howToPlay.SetActive(true);
        mainMenu.SetActive(false);
    }

    public void QuitHowToPlay()
    {
        mainMenu.SetActive(true);
        howToPlay.SetActive(false);
    }

    public void Quit()
    {
        Application.Quit();
    }
}
