using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace AvoiderPlugin
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public class Avoider : MonoBehaviour
    {
        [SerializeField] private Transform avoidee;

        // Variables for detecting and avoiding player
        public float dangerRadius = 5f;
        public float searchRadius = 15f;
        public float avoideeSpeed = 10f;
        public float replanCD = 0.5f;

        // Poisson discs parameters
        public float poissonMinDistance = 2.0f;
        public int poissonAttemptsPerPoint = 25;

        // Variables for avoidee's detection
        public bool useFOV = true;
        public float fovDegrees = 120f;
        public LayerMask obstacleMask = Physics.DefaultRaycastLayers;
        public float eyeHeight = 1.6f;

        // Variables to assist in avoidance
        public float minimumMovement = 2.0f;
        public float waitUntil = 1.0f;  
        public float replanAmount = 3.0f;  

        NavMeshAgent agent;
        readonly List<Vector3> lastSamples = new();
        readonly List<bool> lastHiddenFlags = new();
        Vector3? lastSelected;
        Vector3 lastPlan;

        // Assigns which object is the player
        void Reset()
        {
            var findPlayer = GameObject.FindGameObjectWithTag("Player");
            if (findPlayer) avoidee = findPlayer.transform;
        }

        // Retrieves NavMesh and assigns some avoidance protocols
        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (!agent)
            {
                Debug.LogError("[Avoider] NavMeshAgent required.");
                enabled = false;
                return;
            }

            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        }

        // Main function for avoidance
        IEnumerator Start()
        {
            if (!NavMesh.SamplePosition(transform.position, out _, 2f, NavMesh.AllAreas))
                Debug.LogWarning("[Avoider] No NavMesh found near this object. Bake a NavMesh.");

            if (!avoidee)
                Debug.LogWarning("[Avoider] Avoidee is not assigned. Drag your Player here.");

            while (true)
            {
                if (!avoidee)
                {
                    yield return null;
                    continue;
                }

                float dist = Vector3.Distance(transform.position, AvoideePos());
                if (dist > dangerRadius)
                {
                    if (!agent.pathPending && agent.remainingDistance < 0.25f)
                        agent.isStopped = true;

                    lastSelected = null;
                    yield return null;
                    continue;
                }

                // Decides whether to keep finding escape route or stop
                agent.isStopped = false;
                agent.speed = avoideeSpeed;

                bool newPlan = true;

                if (lastSelected.HasValue)
                {
                    // Maintain target disc unless compromised
                    float distToTarget = Vector3.Distance(transform.position, lastSelected.Value);
                    if (distToTarget > waitUntil && IsHidden(lastSelected.Value))
                    {
                        float avoideeDelta = Vector3.Distance(AvoideePos(), lastPlan);
                        if (avoideeDelta < replanAmount)
                            newPlan = false;
                    }
                }

                // If Statement to find the best escape among options
                if (newPlan)
                {
                    if (FindEscape(out var bestPlan))
                    {
                        if ((bestPlan - transform.position).sqrMagnitude >= (minimumMovement * minimumMovement))
                        {
                            lastSelected = bestPlan;
                            lastPlan = AvoideePos();
                            agent.SetDestination(bestPlan);
                        }
                    }
                    else
                    {
                        var escape = transform.position + (transform.position - AvoideePos()).normalized * Mathf.Max(4f, dangerRadius * 0.75f);
                        if (NavMesh.SamplePosition(escape, out var hit, 4f, NavMesh.AllAreas))
                        {
                            if ((hit.position - transform.position).sqrMagnitude >= (minimumMovement * minimumMovement))
                            {
                                lastSelected = hit.position;
                                lastPlan = AvoideePos();
                                agent.SetDestination(hit.position);
                            }
                        }
                        else
                        {
                            lastSelected = null;
                        }
                    }
                }

                yield return new WaitForSeconds(replanCD);
            }
        }

        // Finds position of avoidee and creates vison vector
        Vector3 AvoideePos()
        {
            var p = avoidee.position;
            p.y += eyeHeight;
            return p;
        }

        // Function to make vision vector point to player
        void FaceTarget(Vector3 worldTarget)
        {
            var pos = transform.position;
            var dir = new Vector3(worldTarget.x, pos.y, worldTarget.z) - pos;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        // Function that finds escape options
        bool FindEscape(out Vector3 best)
        {
            lastSamples.Clear();
            lastHiddenFlags.Clear();
            best = default;

            float size = searchRadius * 2f;
            var sampler = new PoissonDiscSampler(size, size, poissonMinDistance, poissonAttemptsPerPoint);

            Vector3 origin = transform.position;
            Vector3 center = new(origin.x - size * 0.5f, origin.y, origin.z - size * 0.5f);
            Vector3 avoideeFlat = avoidee ? new Vector3(avoidee.position.x, origin.y, avoidee.position.z) : origin;

            bool foundAny = false;
            float bestScore = float.NegativeInfinity;

            foreach (var p in sampler.Samples())
            {
                var world = new Vector3(center.x + p.x, origin.y, center.z + p.y);

                if ((world - origin).sqrMagnitude > searchRadius * searchRadius) continue;
                if (!NavMesh.SamplePosition(world, out var hit, 1.5f, NavMesh.AllAreas)) continue;

                world = hit.position;

                bool hidden = IsHidden(world);

                lastSamples.Add(world);
                lastHiddenFlags.Add(hidden);
                if (!hidden) continue;

                float distanceFromAvoidee = (world - avoideeFlat).sqrMagnitude;
                float distFromPlayer = (world - origin).sqrMagnitude;
                float score = distanceFromAvoidee - 0.25f * distFromPlayer;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = world;
                    foundAny = true;
                }
            }
            return foundAny;
        }

        // Function to determine if the enemy is hiding
        bool IsHidden(Vector3 worldPoint)
        {
            if (useFOV)
            {
                Vector3 flatForward = avoidee.forward;
                flatForward.y = 0f;
                flatForward.Normalize();

                Vector3 toPoint = worldPoint - avoidee.position;
                toPoint.y = 0f;

                if (toPoint.sqrMagnitude > 0.0001f)
                {
                    float ang = Vector3.Angle(flatForward, toPoint);
                    if (ang > fovDegrees * 0.5f)
                        return true; 
                }
            }

            // LOS ray test
            Vector3 start = AvoideePos();
            Vector3 end = worldPoint + Vector3.up * eyeHeight * 0.25f;
            Vector3 dir = end - start;
            float len = dir.magnitude;
            if (len <= 0.01f) return false;

            dir /= len;
            if (Physics.Raycast(start, dir, out RaycastHit hit, len, obstacleMask, QueryTriggerInteraction.Ignore))
                return true; 

            return false; 
        }
    }
}
