using UnityEngine;
using UnityEngine.InputSystem; 

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public float moveSpeed = 3f;

    private CharacterController controller;
    private Vector2 moveInput;
    private PlayerInput playerInput;
    private InputAction movement;

    // Function to call all necessary assets and scripts for player character
    void Awake()
    {
        controller = GetComponent<CharacterController>();
        playerInput = GetComponent<PlayerInput>();
        movement = playerInput.actions["Move"];
    }

    void Update()
    {
        moveInput = movement.ReadValue<Vector2>();

        Vector3 move = new Vector3(moveInput.x, 0, moveInput.y);

        if (move.sqrMagnitude > 0.01f)
        {
            controller.Move(move * moveSpeed * Time.deltaTime);
            transform.rotation = Quaternion.LookRotation(move);
        }
    }
}
