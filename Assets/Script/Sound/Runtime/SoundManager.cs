using UnityEngine;
using System.Collections.Generic;
using Ami.BroAudio;

public class SoundManager : MonoBehaviour
{
    [Header("Son")]
    [SerializeField] private List<MusicEntry> musics;
    [SerializeField] private List<SFX> sfx;
    [SerializeField] private AudioClip gameplayMusic;
    [SerializeField, Range(0f, 1f)] private float gameplayMusicVolume = 0.24f;
    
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

    void Start()
    {
        if (gameplayMusic == null) return;

        var source = gameObject.AddComponent<AudioSource>();
        source.clip = gameplayMusic;
        source.loop = true;
        source.volume = gameplayMusicVolume;
        source.Play();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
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
        => PlaySFX(soundName, position != null ? position.position : (Vector3?)null);

    public void PlaySFX(string soundName, Vector3? position = null, float pitch = 1f, float volume = 1f)
    {
        SFX sound = sfx.Find(s => s.soundName == soundName);
        
        if (sound == null)
        {
            Debug.LogWarning($"Effet sonore introuvable : {soundName}");
            return;
        }
        
        var player = position.HasValue ? BroAudio.Play(sound.sound, position.Value) : BroAudio.Play(sound.sound);
        player?.SetPitch(pitch).SetVolume(volume);
    }
}
