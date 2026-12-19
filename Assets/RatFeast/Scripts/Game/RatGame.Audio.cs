/*
ALGORITHM: RatGame.Audio (plays the sounds, the fridge hum and the music)

1. SetupAudio makes three sound players on the game object:
   1.1 one for quick sound effects (many can overlap),
   1.2 one that loops the fridge hum,
   1.3 one that loops the music, with a low-pass filter that makes it muffled when it is quiet.
2. Sfx(name, volume) gets the sound from RatSynth and plays it once. Very quiet sounds are skipped.
3. SfxAt(name, position, range, volume) plays a sound that gets quieter the further it is from Ruby,
   and is silent beyond the range.
4. SetHum(level) eases the hum's volume toward the level.
5. MusicLevel works out how loud the music should be:
   5.1 Title, loading and story cards: soft. Paused: very soft. Ending: silent.
   5.2 While playing: loudest near a music source (radio, record player), a little in the background,
       and quieter for every Backfire.
6. MusicTick eases the music volume and the muffling filter toward that level.
*/
using UnityEngine;

public partial class RatGame
{
    AudioSource sfxSource;
    AudioSource humSource;
    AudioSource musicSource;
    AudioLowPassFilter musicFilter;
    float humTarget;
    const float MASTER = 1.6f;

    void SetupAudio()
    {
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
        humSource = gameObject.AddComponent<AudioSource>();
        humSource.clip = RatSynth.Hum();
        humSource.loop = true;
        humSource.volume = 0f;
        humSource.Play();
        GameObject m = new GameObject("Music");
        m.transform.SetParent(transform, false);
        musicSource = m.AddComponent<AudioSource>();
        musicSource.clip = RatSynth.Music();
        musicSource.loop = true;
        musicSource.volume = 0f;
        musicFilter = m.AddComponent<AudioLowPassFilter>();
        musicFilter.cutoffFrequency = 2200f;
        musicSource.Play();
    }

    void Sfx(string name, float vol)
    {
        if (vol <= 0.01f || sfxSource == null)
        {
            return;
        }
        AudioClip c = RatSynth.Get(name);
        if (c != null)
        {
            sfxSource.PlayOneShot(c, Mathf.Clamp01(vol * MASTER * settingVolume));
        }
    }

    void SfxAt(string name, Vector3 pos, float range, float vol)
    {
        if (!levelReady)
        {
            return;
        }
        float dx = pos.x - P.pos.x, dy = pos.y - P.pos.y, dz = pos.z - P.pos.z;
        float d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        if (d < range)
        {
            Sfx(name, vol * (1f - d / range));
        }
    }

    void SetHum(float level)
    {
        humTarget = level;
    }

    float MusicLevel()
    {
        if (state == "title" || state == "loading" || state == "story") return 0.03f;
        if (!levelReady || state == "end" || state == "paused") return state == "paused" ? 0.012f : 0f;
        float k = 0f;
        for (int i = 0; i < musics.Count; i++)
        {
            RMusic m = musics[i];
            float d = Hyp(m.pos.x - P.pos.x, m.pos.z - P.pos.z);
            k = Mathf.Max(k, Clamp(1f - d / m.r, 0f, 1f) * m.vol);
        }
        float far = musics.Count > 0 ? (roomH < 1f ? 0.3f : 0.12f) : 0f;
        return 0.045f * Mathf.Max(far, k) * (1f - 0.28f * Mathf.Min(3, backfire));
    }

    void MusicTick(float level)
    {
        if (musicSource == null)
        {
            return;
        }
        float want = Mathf.Clamp01(level * 9f * settingVolume);
        musicSource.volume = Damp(musicSource.volume, want, 2f, dtNow);
        musicFilter.cutoffFrequency = Damp(musicFilter.cutoffFrequency, 420f + 2600f * Clamp(level / 0.05f, 0f, 1f), 2f, dtNow);
        humSource.volume = Damp(humSource.volume, Mathf.Clamp01(humTarget * 4f * settingVolume), 4f, dtNow);
    }
}
