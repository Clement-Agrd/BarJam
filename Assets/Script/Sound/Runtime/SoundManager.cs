using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using Ami.BroAudio;

public class SoundManager : MonoBehaviour
{
    [Header("Son")]
    [SerializeField] private List<MusicEntry> musics;
    [SerializeField] private List<SFX> sfx;
    
    [System.Serializable]
    public class MusicEntry
    {
        public string musicName;
        public SoundID sound;
    }

    [System.Serializable]
    public class SFX
    {
        public string soundName;
        public SoundID sound;
    }

    public static SoundManager Instance { get; private set; }
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void PlayMusic(string musicName)
    {
        MusicEntry music = musics.Find(m => m.musicName == musicName);

        if (music == null)
        {
            Debug.LogWarning($"Musique introuvable : {musicName}");
            return;
        }

        BroAudio.Play(music.sound);
    }

    public void PlaySFX(string soundName, Transform position)
    {
        SFX sound = sfx.Find(s => s.soundName == soundName);
        
        if (sound == null)
        {
            Debug.LogWarning($"Musique introuvable : {soundName}");
            return;
        }
        
        BroAudio.Play(sound.sound);
    }
}
