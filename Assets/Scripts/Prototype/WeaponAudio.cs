using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private float nextWeaponAudioUpdate;
        private readonly Dictionary<WeaponKind,AudioClip> weaponAudioClips=new Dictionary<WeaponKind,AudioClip>();
        private sealed class WeaponVoice
        {
            public AudioSource source;
            public AudioLowPassFilter filter;
            public WeaponKind kind;
            public Transform follow;
            public Vector3 position,localPosition;
            public float gain;
            public bool playerOwned;
        }
        private readonly List<WeaponVoice> weaponVoices=new List<WeaponVoice>();
        private static readonly string[] WeaponAudioNames={"flak","gauss","plasma_blaster","laser","plasma_cannon","railgun","missile","torpedo","mass_driver","particle_lance"};
        private void UpdateWeaponVoice(WeaponVoice voice)
        {
            if(voice.follow!=null)voice.position=voice.follow.TransformPoint(voice.localPosition);
            float distance=voice.playerOwned||ship==null?0f:Vector3.Distance(ship.position,voice.position);
            float scaledDistance=distance*.01f;
            voice.source.volume=voice.gain/(1f+scaledDistance*scaledDistance);
            float muffling=Mathf.InverseLerp(35f,650f,distance);
            voice.filter.enabled=muffling>0f;
            if(voice.filter.enabled)voice.filter.cutoffFrequency=22000f*Mathf.Pow(650f/22000f,muffling);
        }
        private void UpdateWeaponAudio()
        {
            if(Time.unscaledTime<nextWeaponAudioUpdate)return;
            nextWeaponAudioUpdate=Time.unscaledTime+.075f;
            foreach(var voice in weaponVoices)if(!voice.playerOwned&&voice.source!=null&&voice.source.isPlaying)UpdateWeaponVoice(voice);
        }
        private AudioSource PlayWeaponAudio(WeaponKind kind,Vector3 position,Transform follow,float beamDuration,bool playerOwned)
        {
            if(!weaponAudioClips.TryGetValue(kind,out var clip)){
                clip=Resources.Load<AudioClip>("Audio/Weapons/weapon_"+WeaponAudioNames[(int)kind]);
                weaponAudioClips[kind]=clip;
                if(clip==null)Debug.LogWarning("Missing weapon audio: "+kind);
            }
            if(clip==null)return null;
            WeaponVoice voice=null;int same=0;
            foreach(var v in weaponVoices){
                if(v.source.isPlaying){if(v.kind==kind)same++;}
                else if(voice==null)voice=v;
            }
            int limit=kind==WeaponKind.Flak?6:kind==WeaponKind.Gauss?8:12;
            if(same>=limit)return null;
            if(voice==null){
                if(weaponVoices.Count>=48)return null;
                var obj=new GameObject("Weapon audio voice");obj.transform.SetParent(transform,false);
                voice=new WeaponVoice{source=obj.AddComponent<AudioSource>(),filter=obj.AddComponent<AudioLowPassFilter>()};
                voice.source.playOnAwake=false;voice.source.loop=false;voice.source.spatialBlend=0;
                weaponVoices.Add(voice);
            }
            voice.kind=kind;voice.position=position;voice.follow=follow;voice.playerOwned=playerOwned;
            if(follow!=null)voice.localPosition=follow.InverseTransformPoint(position);
            voice.gain=kind==WeaponKind.Flak?.35f:kind==WeaponKind.Gauss?.45f:.75f;
            voice.source.clip=clip;
            voice.source.pitch=beamDuration>0?Mathf.Clamp(clip.length/beamDuration,.1f,3f):Random.Range(.95f,1.05f);
            UpdateWeaponVoice(voice);
            voice.source.Play();
            return voice.source;
        }
    }
}
