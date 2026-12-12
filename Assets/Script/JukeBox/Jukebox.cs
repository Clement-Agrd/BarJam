using UnityEngine;

public class Jukebox : MonoBehaviour
{
    public void Start()
    {
        SoundManager.Instance.PlayMusic("Theme1");
    }

    public void ChangeMusic()
    {
        SoundManager.Instance.PlayMusic("Theme2");
    }
}
