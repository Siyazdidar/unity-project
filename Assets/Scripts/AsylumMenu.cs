using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
public sealed class AsylumMenu : MonoBehaviour
{
    private enum ScreenMode { Home, Playing, Pause, Options, Confirm, Intro }
    private enum Launch { Menu, Fresh, Continue }
    private static Launch nextLaunch;
    public static bool Blocking { get; private set; }
    private ScreenMode mode, parent;
    private AsylumSave checkpoint;
    private AsylumSettings settings;
    private EscapeObjective objective;
    private PlayerController player;
    private AsylumMood mood;
    private Transform eye;
    private Vector3 eyePosition;
    private Quaternion eyeRotation;
    private Renderer[] hands;
    private float originalVolume;
    private GUIStyle type;
    private Texture2D shade;
    private bool titleShot;
    private static readonly Color Accent = new Color(.92f,.38f,.36f);
    private static readonly Color Paper = new Color(.93f,.94f,.9f);
    private static readonly Color Muted = new Color(.78f,.73f,.72f);
    private GUIStyle buttonLabel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        nextLaunch = Launch.Menu;
        Blocking = false;
    }

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        objective = GetComponent<EscapeObjective>();
        eye = GetComponentInChildren<Camera>().transform;
        hands = eye.GetComponentsInChildren<Renderer>();
        originalVolume = AudioListener.volume;
        settings = AsylumSettings.Read();
        checkpoint = AsylumSave.Read();
        mood = gameObject.AddComponent<AsylumMood>();
        shade = new Texture2D(128, 1, TextureFormat.RGBA32, false);
        shade.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < shade.width; i++)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f,.92f,i/127f));
            shade.SetPixel(i,0,new Color(.075f,.014f,.018f,Mathf.Lerp(.98f,.08f,t)));
        }
        shade.Apply();
        Blocking = true;
    }

    private void Start()
    {
        eyePosition = eye.localPosition;
        eyeRotation = eye.localRotation;
        ApplyOptions();
        // All actors finish Start before an automatic restart is applied in Update.
        if (nextLaunch == Launch.Menu)
        {
            titleShot = true;
            foreach (var part in hands) part.forceRenderingOff = true;
            Open(ScreenMode.Home);
        }
    }

    private void ApplyOptions()
    {
        AudioListener.volume = settings.volume;
        player.SensitivityScale = settings.sensitivity;
        player.MotionScale = settings.movement;
        mood.Configure(settings);
    }

    private void Update()
    {
        if (nextLaunch != Launch.Menu)
        {
            bool restore = nextLaunch == Launch.Continue;
            nextLaunch = Launch.Menu;
            Begin(restore);
            return;
        }

        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame)
        {
            if (mode == ScreenMode.Options || mode == ScreenMode.Confirm) Back();
            else if (mode == ScreenMode.Pause) Resume();
            else if (mode == ScreenMode.Playing)
            {
                if (objective.Escaped || MonsterAttackHandler.AnyPlayerDead) Reload(Launch.Menu);
                else Open(ScreenMode.Pause);
            }
        }
        else if (kb.enterKey.wasPressedThisFrame && mode == ScreenMode.Intro)
            Resume();
        else if (kb.enterKey.wasPressedThisFrame && mode == ScreenMode.Home)
            Begin(checkpoint != null);
    }

    private void LateUpdate()
    {
        if (!titleShot) return;
        float t = Time.unscaledTime;
        eye.SetPositionAndRotation(new Vector3(.35f,1.55f,-11.8f),
            Quaternion.Euler(-3f,-15f + Mathf.Sin(t*.16f)*1.4f,0));
    }

    private void Open(ScreenMode page)
    {
        mode = page;
        Blocking = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Back()
    {
        if (mode == ScreenMode.Options) settings.Save();
        mode = parent;
    }

    private void Resume()
    {
        mode = ScreenMode.Playing;
        Blocking = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Begin(bool restore)
    {
        if (!restore) AsylumSave.Clear();
        if (titleShot)
        {
            titleShot = false;
            eye.localPosition = eyePosition;
            eye.localRotation = eyeRotation;
            foreach (var part in hands) part.forceRenderingOff = false;
        }
        objective.BeginRun(restore ? checkpoint : null);
        if (!restore)
        {
            Open(ScreenMode.Intro);
            return;
        }
        Resume();
    }

    private static void Reload(Launch launch)
    {
        nextLaunch = launch;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public static void Retry() => Reload(Launch.Continue);
    public static void Replay() => Reload(Launch.Fresh);

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && mode == ScreenMode.Playing && !MonsterAttackHandler.AnyPlayerDead && !objective.Escaped)
            Open(ScreenMode.Pause);
    }

    private void OnDestroy()
    {
        if (mode == ScreenMode.Options) settings.Save();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        AudioListener.volume = originalVolume;
        Blocking = false;
        if (shade != null) Destroy(shade);
    }

    private static void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void Text(Rect area, string content, int size, Color color, bool bold = false,
                      TextAnchor align = TextAnchor.MiddleLeft)
    {
        type.fontSize = size;
        type.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        type.alignment = align;
        type.normal.textColor = color;
        GUI.Label(area,content,type);
    }

    private bool Button(float x, float y, string title, bool primary = false, float width = 358)
    {
        Rect box = new Rect(x,y,width,52);
        buttonLabel ??= new GUIStyle(GUI.skin.button) { fontSize = 21 };
        Color previous = GUI.backgroundColor;
        GUI.backgroundColor = primary ? new Color(.76f,.32f,.32f) : new Color(.52f,.44f,.44f);
        bool clicked = GUI.Button(box,title,buttonLabel);
        GUI.backgroundColor = previous;
        return clicked;
    }

    private float Slider(float y, string name, float value, float low, float high)
    {
        Text(new Rect(80,y,370,30),name,18,Paper);
        Text(new Rect(436,y,94,30),Mathf.RoundToInt(value*100)+" %",17,Accent,true,TextAnchor.MiddleRight);
        var area = new Rect(82,y+29,444,24);
        float t = Mathf.InverseLerp(low,high,value);
        Fill(new Rect(area.x,area.center.y-2,area.width,4),new Color(.32f,.23f,.23f));
        Fill(new Rect(area.x,area.center.y-2,area.width*t,4),Accent);
        Fill(new Rect(area.x+area.width*t-4,area.y+3,8,18),Paper);
        int id = GUIUtility.GetControlID(FocusType.Passive);
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button==0 && area.Contains(e.mousePosition)) GUIUtility.hotControl=id;
        if (GUIUtility.hotControl == id && (e.type==EventType.MouseDrag || e.type==EventType.MouseDown || e.type==EventType.MouseUp))
        {
            value = Mathf.Lerp(low,high,Mathf.InverseLerp(area.x,area.xMax,e.mousePosition.x));
            if (e.type==EventType.MouseUp) GUIUtility.hotControl=0;
            GUI.changed=true;
            e.Use();
        }
        return value;
    }

    private void Options()
    {
        Text(new Rect(78,66,550,78),"Settings",53,Paper,true);
        settings.volume = Slider(154,"Master volume",settings.volume,0,1);
        settings.ambience = Slider(214,"Hospital ambience",settings.ambience,0,1);
        settings.sensitivity = Slider(274,"Mouse sensitivity",settings.sensitivity,.2f,2f);
        settings.brightness = Slider(334,"Brightness",settings.brightness,.55f,1.7f);
        settings.movement = Slider(394,"Hand movement",settings.movement,0,1);
        if (Button(80,462,settings.shadows ? "Flashlight shadows on" : "Flashlight shadows off",false,450))
        {
            settings.shadows=!settings.shadows;
            GUI.changed=true;
        }
        if (GUI.changed) ApplyOptions();
        if (Button(80,540,"Save",true,221)) Back();
        if (Button(315,540,"Reset",false,215)) { settings = new AsylumSettings(); ApplyOptions(); }
        Text(new Rect(80,609,580,32),"Esc   /   Save and return",16,Muted);
    }

    private void OnGUI()
    {
        if (!Blocking || shade==null) return;
        GUI.depth = -100;
        type ??= new GUIStyle(GUI.skin.label);
        float scale = Mathf.Min(Screen.height/720f, Screen.width/740f);
        Matrix4x4 original = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
        float w = Screen.width/scale, h = Screen.height/scale;
        GUI.DrawTexture(new Rect(0,0,w,h),shade);
        if (!titleShot || mode==ScreenMode.Options || mode==ScreenMode.Confirm)
            Fill(new Rect(0,0,w,h),new Color(.05f,.012f,.016f,.53f));
        GUI.matrix = Matrix4x4.TRS(new Vector3(0,(h-720)*scale*.5f,0),Quaternion.identity,new Vector3(scale,scale,1));
        if (mode==ScreenMode.Options) Options();
        else if (mode==ScreenMode.Intro)
        {
            Text(new Rect(80,110,580,64),"The note",46,Accent,true);
            Text(new Rect(80,196,620,85),"I woke from a coma in an empty hospital ward.\nSomeone had left a note beside my bed.",25,Paper);
            Text(new Rect(80,300,620,132),"“Four keys. I hid them around the hospital.\nFind all four, then get out through the main entrance.”",25,Paper);
            if (Button(80,482,"Get up",true)) Resume();
        }
        else if (mode==ScreenMode.Confirm)
        {
            Text(new Rect(78,175,640,85),"Start a new game?",50,Paper,true);
            Text(new Rect(80,265,640,46),"This will replace your last checkpoint.",21,Paper);
            if (Button(80,354,"Start new game",true)) Begin(false);
            if (Button(80,418,"Cancel")) Back();
        }
        else
        {
            bool home = mode==ScreenMode.Home;
            Text(new Rect(74,102,620,106),home ? "Exit" : "Pause",78,Accent,true);
            Text(new Rect(80,205,650,38),home ? "Find four keys and escape the hospital." :
                $"Keys found   {objective.Collected} / 4",21,Muted);
            float row=287;
            if (!home || checkpoint!=null)
            {
                string caption = home ? $"Continue     {checkpoint.Count} / 4" : "Resume";
                if (Button(80,row,caption,true)) { if (home) Begin(true); else Resume(); }
                row+=64;
            }
            if (home && Button(80,row,"New game",checkpoint==null))
            {
                if (checkpoint==null) Begin(false);
                else { parent=mode; mode=ScreenMode.Confirm; }
            }
            if (home) row+=64;
            if (Button(80,row,"Settings")) { parent=mode; mode=ScreenMode.Options; }
            row+=64;
            if (!home && Button(80,row,"Main menu")) Reload(Launch.Menu);
            if (home && Button(80,row,"Quit"))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            Text(new Rect(80,581,630,30),"WASD   Move      Shift   Run      Ctrl   Crouch",17,Muted);
            Text(new Rect(80,615,650,30),"E   Interact      F   Flashlight      Space   Jump      Esc   Pause",17,Muted);
            Fill(new Rect(80,666,450,1),new Color(.64f,.42f,.42f,.35f));
            Text(new Rect(80,673,660,30),"Progress saves after each key.",16,Accent);
        }
        GUI.matrix=original;
    }
}
