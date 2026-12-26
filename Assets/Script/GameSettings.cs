// Global difficulty settings, edited from the Settings screen.
public static class GameSettings
{
    public static int   asteroidCount = 8;    // asteroids kept alive around the player
    public static float asteroidSpeed = 5f;   // m/s drift speed of large asteroids
    public static int   enemyCount    = 2;    // hostile NPC ships kept alive
    public static int   allyCount     = 1;    // friendly NPC ships kept alive
    public static float npcSkill      = 1f;   // multiplies NPC turn rate, thrust and fire rate
    public static float mouseSens     = 0.55f;
    public static bool  invertY       = false;

    // How loud, 0-1. Remembered, like auto-aim: nobody wants to turn it down twice.
    static float sound = -1f, music = -1f;
    public static float volume // everything but the music
    {
        get { if (sound < 0f) sound = UnityEngine.Mathf.Clamp01(UnityEngine.PlayerPrefs.GetFloat("vol_sound", 0.8f)); return sound; }
        set { if (value == volume) return; sound = value; UnityEngine.PlayerPrefs.SetFloat("vol_sound", value); }
    }
    public static float Music
    {
        get { if (music < 0f) music = UnityEngine.Mathf.Clamp01(UnityEngine.PlayerPrefs.GetFloat("vol_music", 0.7f)); return music; }
        set { if (value == Music) return; music = value; UnityEngine.PlayerPrefs.SetFloat("vol_music", value); }
    }

    // Auto-aim: the guns swing onto whatever is locked near the nose. Remembered.
    static int autoAim = -1;
    public static bool AutoAim
    {
        get { if (autoAim < 0) autoAim = UnityEngine.PlayerPrefs.GetInt("auto_aim", 1); return autoAim == 1; }
        set
        {
            if (value == AutoAim) return;
            autoAim = value ? 1 : 0;
            UnityEngine.PlayerPrefs.SetInt("auto_aim", autoAim);
            UnityEngine.PlayerPrefs.Save();
        }
    }

    // The landing gear comes down by itself over a world, unless the pilot last folded it.
    static int legs = -1;
    public static bool LandingGear
    {
        get { if (legs < 0) legs = UnityEngine.PlayerPrefs.GetInt("landing_gear", 1); return legs == 1; }
        set
        {
            if (value == LandingGear) return;
            legs = value ? 1 : 0;
            UnityEngine.PlayerPrefs.SetInt("landing_gear", legs);
        }
    }

    public static void ApplyEasy()
    {
        asteroidCount = 5;  asteroidSpeed = 3f;
        enemyCount    = 1;  allyCount     = 2;  npcSkill = 0.7f;
    }

    public static void ApplyNormal()
    {
        asteroidCount = 8;  asteroidSpeed = 5f;
        enemyCount    = 2;  allyCount     = 1;  npcSkill = 1f;
    }

    public static void ApplyHard()
    {
        asteroidCount = 14; asteroidSpeed = 9f;
        enemyCount    = 4;  allyCount     = 1;  npcSkill = 1.5f;
    }
}
