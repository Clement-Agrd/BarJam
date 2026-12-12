using UnityEngine;

public class TestSound : MonoBehaviour
{
    public void PlaySounds()
    {
        SoundManager.Instance.PlaySFX("Gun", transform);
    }
}
