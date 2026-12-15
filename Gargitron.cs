using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class Gargitron : MonoBehaviour
{
    private enum AIState
    {
        Chase,
        Stalk
    }
    public bool isRun;
    [Header("References")]
    public NavMeshAgent agent;
    [SerializeField] private Transform player;
    [SerializeField] private string stalkPointsParentName = "StalkPoints";

    [Header("Fast Pace Tuning")]
    public float chaseSpeed = 15f;
    public float chaseBurstDuration = 2.0f;
    public float stalkDuration = 1.1f;
    public float pathUpdateInterval = 0.1f;
    [Range(0f, 1f)] public float stalkChanceAfterBurst = 0.45f;

    [Header("Field of View")]
    public bool activeSight;
    public int rayCount = 20;
    public float viewAngle = 180f;
    public float rayRange = 40f;
    public float fovInterval = 0.2f;
    public float eyeHeight = 1.0f;

    [Header("Stalk Points")]
    public List<Transform> stalkerPool = new List<Transform>();

    private AIState currentState = AIState.Chase;
    private Coroutine stateRoutine;
    private Coroutine fovRoutine;

    private void Start()
    {
        if (agent == null)
        {
            agent = GetComponent<NavMeshAgent>();
        }
        if (player == null)
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj == null)
            {
                playerObj = GameObject.Find("Player");
            }

            if (playerObj != null)
            {
                player = playerObj.transform;
            }
        }

        if (player == null)
        {
            Debug.LogWarning($"{nameof(Gargitron)}: No Player found. Disabling AI.", this);
            enabled = false;
            return;
        }

        CollectStalkPoints();
        fovRoutine = StartCoroutine(FOVRoutine());
        SwitchState(AIState.Chase);
    }
    void Update()
    {
        if (isRun)
        {
            agent.SetDestination(player.position);
        }
    }

    private void OnDisable()
    {
        if (stateRoutine != null)
        {
            StopCoroutine(stateRoutine);
            stateRoutine = null;
        }

        if (fovRoutine != null)
        {
            StopCoroutine(fovRoutine);
            fovRoutine = null;
        }
    }

    private void CollectStalkPoints()
    {
        stalkerPool.Clear();

        GameObject parentObj = GameObject.Find(stalkPointsParentName);
        if (parentObj == null)
        {
            return;
        }

        foreach (Transform child in parentObj.transform)
        {
            if (child != null && child != parentObj.transform)
            {
                stalkerPool.Add(child);
            }
        }
    }

    private void SwitchState(AIState nextState)
    {
        if (nextState == AIState.Stalk && stalkerPool.Count == 0)
        {
            nextState = AIState.Chase;
        }

        currentState = nextState;

        if (stateRoutine != null)
        {
            StopCoroutine(stateRoutine);
            stateRoutine = null;
        }

        switch (currentState)
        {
            case AIState.Chase:
                stateRoutine = StartCoroutine(ChaseRoutine());
                break;
            case AIState.Stalk:
                stateRoutine = StartCoroutine(StalkRoutine());
                break;
        }
    }

    private IEnumerator ChaseRoutine()
    {
        agent.isStopped = false;
        isRun = true;
        agent.speed = chaseSpeed;

        float elapsed = 0f;
        float pathTimer = 0f;

        while (elapsed < chaseBurstDuration)
        {
            if (!agent.isOnNavMesh)
            {
                yield return null;
                continue;
            }

            float dt = Time.deltaTime;
            pathTimer -= dt;
            elapsed += activeSight ? dt * 0.5f : dt;

            yield return null;
        }

        if (stalkerPool.Count > 0 && Random.value < stalkChanceAfterBurst)
        {
            isRun = false;
            SwitchState(AIState.Stalk);
        }
        else
        {
            SwitchState(AIState.Chase);
        }
    }

    private IEnumerator StalkRoutine()
    {
        isRun = false;
        int index = Random.Range(0, stalkerPool.Count);
        Transform chosenPoint = stalkerPool[index];

        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.speed = 0f;

        if (NavMesh.SamplePosition(chosenPoint.position, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
        }
        else
        {
            transform.position = chosenPoint.position;
        }

        float timer = 0f;
        while (timer < stalkDuration)
        {
            Vector3 lookTarget = new Vector3(player.position.x, transform.position.y, player.position.z);
            transform.LookAt(lookTarget);

            if (activeSight && Vector3.Distance(transform.position, player.position) < 15f)
            {
                break;
            }

            timer += Time.deltaTime;
            yield return null;
        }

        agent.isStopped = false;
        SwitchState(AIState.Chase);
    }

    private IEnumerator FOVRoutine()
    {
        while (true)
        {
            FOVRays();
            yield return new WaitForSeconds(fovInterval);
        }
    }

    private void FOVRays()
    {
        if (player == null)
        {
            activeSight = false;
            return;
        }

        bool sawPlayerThisTick = false;
        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        float angleStep = rayCount > 1 ? viewAngle / (rayCount - 1) : 0f;
        float startAngle = -viewAngle / 2f;

        for (int i = 0; i < rayCount; i++)
        {
            float angle = startAngle + i * angleStep;
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * transform.forward;

            Debug.DrawRay(origin, direction * rayRange, Color.red, fovInterval);

            if (Physics.Raycast(origin, direction, out RaycastHit hit, rayRange))
            {
                if (hit.collider.CompareTag("Player") || hit.transform == player || hit.transform.IsChildOf(player))
                {
                    sawPlayerThisTick = true;
                    break;
                }
            }
        }

        activeSight = sawPlayerThisTick;
    }
}