using UnityEngine;

namespace MovementTemplate
{
    /// <summary>
    /// Physics prop. With Push it shoves the player out of the way (and hands over some of its velocity);
    /// with Ignore it is solid but never moves the player. The player can also shove it by walking into it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PushableProp : MonoBehaviour, IPlayerPusher
    {
        public PlayerInteraction interaction = PlayerInteraction.Push;

        [Header("Pushed by the player")]
        public bool playerCanPush = true;
        [Tooltip("Speed the prop reaches when the player walks into it.")] public float playerPushSpeed = 1.5f;

        Rigidbody body;

        public PlayerInteraction Interaction => interaction;
        public Vector3 Velocity => body != null ? body.linearVelocity : Vector3.zero;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        /// <summary>Called by the motor when the player walks into this prop.</summary>
        public void PushedByPlayer(Vector3 direction)
        {
            direction = MotorMath.Flat(direction);
            if (!playerCanPush || direction.sqrMagnitude < 0.01f) return;
            direction.Normalize();
            float missing = playerPushSpeed - Vector3.Dot(body.linearVelocity, direction);
            if (missing > 0f) body.AddForce(direction * missing, ForceMode.VelocityChange);
        }
    }
}
