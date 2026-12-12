using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    public void Play()
    {
        SceneManager.LoadScene("BarJam_Salle");
    }

    public void Quit()
    {
        Application.Quit();
    }
}
