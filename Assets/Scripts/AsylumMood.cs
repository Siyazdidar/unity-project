using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class AsylumMood : MonoBehaviour
{
    private Light lamp;
    private AudioSource air;
    private AudioClip hum, chime;
    private VolumeProfile profile;
    private ColorAdjustments grade;
    public bool FlashlightOn => lamp.enabled;

    private void Awake()
    {
        Camera cam = GetComponentInChildren<Camera>();
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var mount = new GameObject("Pocket torch");
        mount.transform.SetParent(cam.transform,false);
        mount.transform.localPosition = new Vector3(.12f,-.09f,.22f);
        lamp = mount.AddComponent<Light>();
        lamp.type = LightType.Spot;
        lamp.range = 18f;
        lamp.spotAngle = 57f;
        lamp.innerSpotAngle = 24f;
        lamp.intensity = 4f;
        lamp.color = new Color(1,.88f,.71f);
        lamp.enabled = false;
        var volume = mount.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile = profile;
        grade = profile.Add<ColorAdjustments>();
        grade.saturation.Override(-18f);
        grade.contrast.Override(9f);
        grade.colorFilter.Override(new Color(.9f,.96f,1f));
        profile.Add<Vignette>().intensity.Override(.22f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .024f;
        RenderSettings.fogColor = new Color(.09f,.13f,.15f);
        air = mount.AddComponent<AudioSource>();
        air.loop = true;
        const int rate = 16000;
        var samples = new float[rate*4];
        for(int i=0;i<samples.Length;i++){
            float t=i/(float)rate;
            samples[i]=.065f*Mathf.Sin(2*Mathf.PI*51*t)+.035f*Mathf.Sin(2*Mathf.PI*76*t)*Mathf.Cos(Mathf.PI*t*.5f);
        }
        hum=AudioClip.Create("Ventilation",samples.Length,1,rate,false);
        hum.SetData(samples,0);
        air.clip=hum;
        air.Play();
        samples=new float[rate/2];
        for(int i=0;i<samples.Length;i++){
            float t=i/(float)rate;
            samples[i]=.22f*Mathf.Sin(2*Mathf.PI*1468*t)*Mathf.Exp(-14*t)*Mathf.Clamp01(t*350);
        }
        chime=AudioClip.Create("Key ring",samples.Length,1,rate,false);
        chime.SetData(samples,0);
    }

    internal void Configure(AsylumSettings options){
        grade.postExposure.Override(Mathf.Log(options.brightness,2)-.42f);
        air.volume=options.ambience;
        lamp.shadows=options.shadows?LightShadows.Soft:LightShadows.None;
    }
    public void SetFlashlight(bool on)=>lamp.enabled=on;
    public void KeySound()=>air.PlayOneShot(chime);
    private void Update(){
        if(!AsylumMenu.Blocking && !MonsterAttackHandler.AnyPlayerDead && GetComponent<PlayerController>().enabled &&
           Keyboard.current!=null && Keyboard.current.fKey.wasPressedThisFrame) SetFlashlight(!FlashlightOn);
    }
    private void OnDestroy(){Destroy(profile);Destroy(hum);Destroy(chime);}
}
