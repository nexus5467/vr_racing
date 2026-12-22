using UnityEngine;

namespace VRRacing.Desktop
{
    public sealed class R09AudioBank : ScriptableObject
    {
        public AudioClip[] score;
        public AudioClip[] ambient;
        public AudioClip[] accents;
        public AudioClip[] engines;
        public Material contact;
        public Material brakes;
        public Material[] liveries;
    }
}
