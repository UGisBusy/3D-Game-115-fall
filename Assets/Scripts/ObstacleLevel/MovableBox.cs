using EffectSystem;
using PlayerSystem;
using UnityEngine;

namespace ObstacleLevel
{
    /// <summary>
    /// Movable Env Obj. A small box that let the Player pushes just by walking/dashing into it.
    ///   Player pushes a side   -> the box is free to move, physics pushes it at the Player's speed
    ///   Player stops pushing   -> the box stops at once, no sliding more
    ///   A blade spins into it  -> passes through, the Crate and Blade layers
    ///                             don't collide (Layer Collision Matrix)
    ///   Stuck (e.g. in a corner) -> pushing it for StuckTime sends it back to its start
    ///   Caught on a seam       -> pushed but not moving for SeamHopDelay, with nothing in the way above the floor:
    ///                             the floor just ahead is level or at most SeamMaxStep higher (where two
    ///                             floors meet), so it lifts just over it and slides on. A higher step stays blocked.
    /// Its weight is the Rigidbody's mass: a heavier box takes longer to reach the Player's speed.
    /// </summary>
    public class MovableBox : PushableBox
    {
        private const float SlideSoundSpeed = 0.2f; // slower than this, it is standing still
        private const float StuckTime = 1f; // seconds of pushing without moving before it checks if it is stuck
        private const float PlayerRoom = 1f; // free space the Player needs next to a side, to push it from there

        // Two floor colliders side by side: the crate's bottom edge can catch on the next one's side, even at the
        // same height (it sinks a hair into the floor), or on a step of a few centimeters.
        private const float SeamHopDelay = 0.1f; // seconds pushed without moving before it tries to hop
        private const float SeamMaxStep = 0.08f; // the highest floor edge it hops onto
        private const float SeamClearance = 0.02f; // lifted this much above that edge

        // The box's four sides, in its own space
        private static readonly Vector3[] Sides =
        {
            Vector3.forward,
            Vector3.back,
            Vector3.right,
            Vector3.left,
        };

        [Tooltip("Plays while the Player pushes it and it is moving.")]
        [SerializeField]
        private LoopingSound slideSound;

        private bool isPushed; // the Player pushed a side in the last physics step
        private float pushedStillTime; // how long the Player has pushed it without it moving
        private float seamStillTime; // the same, for the seam hop
        private Vector3 pushDirection; // the way the Player pushed last, flat

        protected override void OnPushed(Player player, Vector3 direction)
        {
            isPushed = true;
            pushDirection = direction;
            Unlock();
        }

        protected override void Step()
        {
            if (!isPushed)
            {
                Lock();
            }

            Vector3 velocity = Body.linearVelocity;
            velocity.y = 0f; // falling is not sliding
            bool moving = velocity.magnitude > SlideSoundSpeed;
            slideSound.SetPlaying(isPushed && moving);
            CheckStuck(isPushed && !moving);
            CheckSeam(isPushed && !moving);

            isPushed = false; // OnCollisionStay sets it again if the Player is still pushing
        }

        // Pushed without moving for SeamHopDelay: tries to hop the seam in front of it.
        private void CheckSeam(bool pushedButStill)
        {
            if (!pushedButStill)
            {
                seamStillTime = 0f;
                return;
            }

            seamStillTime += Time.fixedDeltaTime;
            if (seamStillTime < SeamHopDelay)
            {
                return;
            }

            seamStillTime = 0f;
            TryHopSeam();
        }

        private static readonly RaycastHit[] floorHits = new RaycastHit[8];

        // Nothing in the way above the floor (FreeDistance leaves out the bottom), and the floor just past the front
        // is at most SeamMaxStep higher than the box's bottom: lift the box just above it.
        private void TryHopSeam()
        {
            if (FreeDistance(pushDirection, 0.2f, null) < 0.15f)
            {
                return; // a real wall or another box
            }

            Bounds box = Bounds;
            float reach = Mathf.Abs(Vector3.Dot(box.extents, Abs(pushDirection))) + 0.1f;
            Vector3 probe =
                new Vector3(box.center.x, box.max.y + 0.1f, box.center.z) + pushDirection * reach;

            int count = Physics.RaycastNonAlloc(
                probe,
                Vector3.down,
                floorHits,
                box.size.y + 0.5f,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore
            );

            float floor = float.NegativeInfinity;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider other = floorHits[i].collider;
                if (other.TryGetComponent(out PushableBox _) || other.TryGetComponent(out Player _))
                {
                    continue;
                }
                if (floorHits[i].distance < nearest)
                {
                    nearest = floorHits[i].distance;
                    floor = floorHits[i].point.y;
                }
            }

            if (float.IsNegativeInfinity(floor))
            {
                return; // nothing ahead: an edge, the box slides off it by itself
            }

            float rise = floor - box.min.y;
            if (rise > SeamMaxStep)
            {
                return; // a real step: stays blocked
            }

            MoveTo(Body.position + Vector3.up * (Mathf.Max(rise, 0f) + SeamClearance));
        }

        private static Vector3 Abs(Vector3 v) =>
            new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // Pushed without moving for StuckTime: if it really is stuck, it goes back to its start.
        private void CheckStuck(bool pushedButStill)
        {
            if (!pushedButStill)
            {
                pushedStillTime = 0f; // reset the timer
                return;
            }

            pushedStillTime += Time.fixedDeltaTime;

            if (pushedStillTime >= StuckTime)
            {
                pushedStillTime = 0f;

                if (IsStuck())
                {
                    Break();
                }
            }
        }

        // Stuck: on every side it either can't move, or there is no room on the other side for the Player to push from.
        private bool IsStuck()
        {
            foreach (Vector3 localSide in Sides)
            {
                Vector3 side = transform.TransformDirection(localSide);
                bool canMove = FreeDistance(side, 0.5f, null) > 0.45f;
                bool roomToPush = FreeDistance(-side, PlayerRoom, null) + 0.01f >= PlayerRoom;

                if (canMove && roomToPush)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
