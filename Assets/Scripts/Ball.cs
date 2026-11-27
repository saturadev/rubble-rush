using UnityEngine;

namespace Rubble
{
    public enum BallKind { Iron, Bomb }

    /// The wrecking ball in flight: reports hits to the game.
    public class Ball : MonoBehaviour
    {
        public BallKind kind;
        public Rigidbody rb;
        public bool exploded, sunk, hitSomething;
        public float flyT;

        void OnCollisionEnter(Collision c)
        {
            if (Game.I != null) Game.I.BallHit(this, c);
        }
    }
}
