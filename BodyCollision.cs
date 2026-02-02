using UnityEngine;

public class BodyCollision : MonoBehaviour
{
    public System.Action<Collision2D> OnCollide;
    public System.Action<Collider2D> OnTriggerCollide;

    void OnCollisionEnter2D(Collision2D collision)
    {
        OnCollide?.Invoke(collision);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        OnTriggerCollide?.Invoke(other);
    }
}