using UnityEngine;
using UnityEngine.AI;

public class EnemyController : MonoBehaviour
{

    NavMeshAgent agent;

    // Function that calls GetNMA when the game starts
    private void Awake()
    {
        GetNMA();
    }

    private void Update()
    {
        
    }

    // Function that retrieves NavMesh so that the enemy can read it 
    void GetNMA()
    {
        

        if (gameObject.GetComponent<NavMeshAgent>() == null)
        {
            Debug.LogWarning("Enemy Does not have a NavMeshAgent");
        }

        agent = gameObject.GetComponent<NavMeshAgent>();
    }





}
