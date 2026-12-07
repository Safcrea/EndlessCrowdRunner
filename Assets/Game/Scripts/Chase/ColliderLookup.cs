using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Maps physics query hits back to gameplay objects. Pools and the chaser pack register their objects once,
    /// when they are created, so physics callers resolve a hit with a dictionary lookup instead of GetComponent.
    /// </summary>
    public sealed class ColliderLookup : MonoBehaviour
    {
        readonly Dictionary<Collider, Obstacle> obstacles = new(256);
        readonly Dictionary<Rigidbody, Runner> runners = new(96);

        public void Register(Obstacle obstacle) => obstacles[obstacle.Shape] = obstacle;

        public void Register(Runner runner)
        {
            var bodies = runner.Body.Bodies;
            for (int i = 0; i < bodies.Length; i++) runners[bodies[i]] = runner;
        }

        public bool TryGetObstacle(Collider collider, out Obstacle obstacle) =>
            obstacles.TryGetValue(collider, out obstacle);

        public bool TryGetRunner(Rigidbody body, out Runner runner)
        {
            if (body) return runners.TryGetValue(body, out runner);
            runner = null;
            return false;
        }
    }
}
