using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private float weaponMuffling;
        private readonly Dictionary<WeaponKind,AudioClip> weaponAudioClips=new Dictionary<WeaponKind,AudioClip>();
        private sealed class WeaponVoice
        {
            public AudioSource source;
            public AudioLowPassFilter filter;
            public WeaponKind kind;
            public Transform follow;
            public Vector3 position,localPosition;
            public float gain;
        }
        private readonly List<WeaponVoice> weaponVoices=new List<WeaponVoice>();
        private static readonly string[] WeaponAudioNames={"flak","gauss","plasma_blaster","laser","plasma_cannon","railgun","missile","torpedo","mass_driver","particle_lance"};
        private void UpdateWeaponVoice(WeaponVoice voice)
        {
            if(voice.follow!=null)voice.position=voice.follow.TransformPoint(voice.localPosition);
            float distance=ship==null?0:Vector3.Distance(ship.position,voice.position);
            float attenuation=1f/(1f+Mathf.Pow(distance/100f,2));
            voice.source.volume=voice.gain*attenuation*Mathf.Lerp(1f,.45f,weaponMuffling);
            voice.filter.enabled=weaponMuffling>.001f;
            voice.filter.cutoffFrequency=Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f),Mathf.Log(350f),weaponMuffling));
        }
        private void UpdateWeaponAudio()
        {
            foreach(var voice in weaponVoices)if(voice.source!=null&&voice.source.isPlaying)UpdateWeaponVoice(voice);
        }
        private AudioSource PlayWeaponAudio(WeaponKind kind,Vector3 position,Transform follow,float beamDuration)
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
            voice.kind=kind;voice.position=position;voice.follow=follow;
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
