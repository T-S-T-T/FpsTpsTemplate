using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MovementTemplate
{
    /// <summary>
    /// Plays an <see cref="AnimationSet"/> on a real character. Put it next to the model's Animator (no Animator
    /// Controller needed) and assign the motor and a set. Use a second one for the first-person arms.
    /// Turn off <see cref="GreyboxAnimationDriver"/> once the grey box is gone.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(105)]
    public class AnimationSetDriver : MonoBehaviour
    {
        public PlayerMotor motor;
        public AnimationSet animationSet;

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] clips;
        float[] weights;
        int current = -1;
        float landTimer;

        /// <summary>The state being shown, useful when debugging a set.</summary>
        public CharacterAnimation State { get; private set; }

        void OnEnable()
        {
            if (motor == null) motor = GetComponentInParent<PlayerMotor>();
            if (motor != null) motor.Landed += OnLanded;
            Build();
        }

        void OnDisable()
        {
            if (motor != null) motor.Landed -= OnLanded;
            if (graph.IsValid()) graph.Destroy();
            current = -1;
        }

        /// <summary>Swaps the set at runtime, for example when the character changes weapon.</summary>
        public void SetAnimationSet(AnimationSet set)
        {
            animationSet = set;
            if (isActiveAndEnabled) Build();
        }

        void Build()
        {
            if (graph.IsValid()) graph.Destroy();
            current = -1;
            if (animationSet == null || animationSet.entries.Count == 0) return;

            int count = animationSet.entries.Count;
            graph = PlayableGraph.Create("AnimationSet " + name);
            mixer = AnimationMixerPlayable.Create(graph, count);
            clips = new AnimationClipPlayable[count];
            weights = new float[count];
            for (int i = 0; i < count; i++)
            {
                AnimationClip clip = animationSet.entries[i].clip;
                if (clip == null) continue;
                clips[i] = AnimationClipPlayable.Create(graph, clip);
                graph.Connect(clips[i], 0, mixer, i);
            }
            var animator = GetComponent<Animator>();
            animator.applyRootMotion = false; // the motor moves the character
            AnimationPlayableOutput.Create(graph, "Animation", animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        void OnLanded(float fallSpeed)
        {
            if (fallSpeed > 3f) landTimer = 0.2f;
        }

        void Update()
        {
            if (motor == null || motor.profile == null || !graph.IsValid()) return;
            float dt = Time.deltaTime;
            landTimer = Mathf.Max(0f, landTimer - dt);

            CharacterAnimation next = PickState();
            int target = animationSet.IndexFor(next);
            if (target < 0) return;

            bool restart = next != State && IsOneShot(next);
            State = next;
            if (target != current || restart)
            {
                clips[target].SetTime(0);
                bool first = current < 0;
                current = target;
                if (first) weights[target] = 1f; // do not blend in from the bind pose
            }

            AnimationSet.Entry entry = animationSet.entries[target];
            clips[target].SetSpeed(entry.speed * SpeedScale(next, entry.clip));

            float step = dt / Mathf.Max(0.01f, animationSet.blendTime);
            float sum = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = Mathf.MoveTowards(weights[i], i == current ? 1f : 0f, step);
                sum += weights[i];
            }
            for (int i = 0; i < weights.Length; i++)
                if (clips[i].IsValid()) mixer.SetInputWeight(i, sum > 0f ? weights[i] / sum : 0f);
        }

        CharacterAnimation PickState()
        {
            float speed = motor.HorizontalSpeed;
            bool moving = speed > 0.3f;
            switch (motor.Mode)
            {
                case MoveMode.Air: return motor.Velocity.y > 0f ? CharacterAnimation.Jump : CharacterAnimation.Fall;
                case MoveMode.Slide: return CharacterAnimation.Slide;
                case MoveMode.Vault: return CharacterAnimation.Vault;
                case MoveMode.Mantle: return CharacterAnimation.Mantle;
                case MoveMode.WallRun: return motor.WallSide < 0 ? CharacterAnimation.WallRunLeft : CharacterAnimation.WallRunRight;
                case MoveMode.Ladder: return CharacterAnimation.Ladder;
                case MoveMode.Climb: return CharacterAnimation.Climb;
                case MoveMode.Swim: return moving ? CharacterAnimation.Swim : CharacterAnimation.SwimIdle;
            }
            if (motor.Stance == Stance.Crouching) return moving ? CharacterAnimation.CrouchWalk : CharacterAnimation.CrouchIdle;
            if (landTimer > 0f && !moving) return CharacterAnimation.Land;
            if (!moving) return CharacterAnimation.Idle;
            return speed > motor.profile.walkSpeed * 1.15f ? CharacterAnimation.Sprint : CharacterAnimation.Walk;
        }

        static bool IsOneShot(CharacterAnimation state)
        {
            return state == CharacterAnimation.Jump || state == CharacterAnimation.Land
                   || state == CharacterAnimation.Vault || state == CharacterAnimation.Mantle;
        }

        /// <summary>Matches playback to how fast the character really moves.</summary>
        float SpeedScale(CharacterAnimation state, AnimationClip clip)
        {
            MovementProfile p = motor.profile;
            float speed = motor.HorizontalSpeed;
            switch (state)
            {
                case CharacterAnimation.Walk: return speed / Mathf.Max(0.1f, p.walkSpeed);
                case CharacterAnimation.Sprint: return speed / Mathf.Max(0.1f, p.sprintSpeed);
                case CharacterAnimation.CrouchWalk: return speed / Mathf.Max(0.1f, p.crouchSpeed);
                case CharacterAnimation.Swim: return speed / Mathf.Max(0.1f, p.swimSpeed);
                case CharacterAnimation.Ladder: return motor.Velocity.y / Mathf.Max(0.1f, p.ladderSpeed); // backwards going down
                case CharacterAnimation.Climb:
                    float climb = Mathf.Abs(motor.Velocity.y) > 0.1f ? motor.Velocity.y : speed;
                    return climb / Mathf.Max(0.1f, p.climbSpeed);
                case CharacterAnimation.Vault: return clip.length / Mathf.Max(0.05f, p.vaultDuration);
                case CharacterAnimation.Mantle: return clip.length / Mathf.Max(0.05f, p.mantleDuration);
                default: return 1f;
            }
        }
    }
}
