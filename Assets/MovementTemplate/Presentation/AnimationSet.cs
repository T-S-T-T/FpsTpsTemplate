using System;
using System.Collections.Generic;
using UnityEngine;

namespace MovementTemplate
{
    /// <summary>What the character is doing, as far as animation is concerned.</summary>
    public enum CharacterAnimation
    {
        Idle, Walk, Sprint, CrouchIdle, CrouchWalk,
        Jump, Fall, Land,
        Slide, Vault, Mantle,
        WallRunLeft, WallRunRight,
        Ladder, Climb,
        SwimIdle, Swim
    }

    /// <summary>
    /// Maps each movement state to an animation clip. Every game makes its own set, one for the third-person
    /// body and one for the first-person arms, and never touches the movement code.
    /// </summary>
    [CreateAssetMenu(menuName = "Movement Template/Animation Set", fileName = "AnimationSet")]
    public class AnimationSet : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public CharacterAnimation state;
            public AnimationClip clip;
            [Tooltip("Playback speed. For walking, sprinting, climbing and swimming it is scaled by the actual speed.")]
            public float speed = 1f;
        }

        [Tooltip("Seconds to blend from one clip to the next.")] public float blendTime = 0.15f;
        [Tooltip("States without a clip use the closest one that has a clip, for example Sprint uses Walk.")]
        public List<Entry> entries = new List<Entry>();

        void Reset()
        {
            entries.Clear();
            foreach (CharacterAnimation state in Enum.GetValues(typeof(CharacterAnimation)))
                entries.Add(new Entry { state = state });
        }

        /// <summary>Index of the entry to play for a state, following the fallbacks, or -1 if nothing fits.</summary>
        public int IndexFor(CharacterAnimation state)
        {
            for (int guard = 0; guard < 6; guard++)
            {
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i].state == state && entries[i].clip != null) return i;
                if (state == CharacterAnimation.Idle) return -1;
                state = Fallback(state);
            }
            return -1;
        }

        static CharacterAnimation Fallback(CharacterAnimation state)
        {
            switch (state)
            {
                case CharacterAnimation.Sprint: return CharacterAnimation.Walk;
                case CharacterAnimation.CrouchWalk: return CharacterAnimation.CrouchIdle;
                case CharacterAnimation.Jump: return CharacterAnimation.Fall;
                case CharacterAnimation.Slide: return CharacterAnimation.CrouchIdle;
                case CharacterAnimation.Vault: return CharacterAnimation.Mantle;
                case CharacterAnimation.WallRunLeft:
                case CharacterAnimation.WallRunRight: return CharacterAnimation.Sprint;
                case CharacterAnimation.Climb: return CharacterAnimation.Ladder;
                case CharacterAnimation.Swim: return CharacterAnimation.SwimIdle;
                default: return CharacterAnimation.Idle;
            }
        }
    }
}
