using System.Collections.Generic;
using UnityEngine;

namespace BreakpointVR
{
    /// <summary>Owns a fixed pool of wall chunks. Chunks break locally and auto-reset.</summary>
    public sealed class BreakableStructure : MonoBehaviour
    {
        private readonly List<DestructiblePiece> pieces = new List<DestructiblePiece>(32);

        public void Register(DestructiblePiece piece)
        {
            if (piece != null) pieces.Add(piece);
        }

        public void ApplyImpact(Vector3 point, Vector3 impulse)
        {
            float radius = 0.95f;
            float impulseStrength = Mathf.Clamp(impulse.magnitude, 2.5f, 10f);
            for (int i = 0; i < pieces.Count; i++)
            {
                DestructiblePiece piece = pieces[i];
                if (piece == null || piece.IsBroken) continue;
                float distance = Vector3.Distance(piece.transform.position, point);
                if (distance <= radius)
                {
                    float falloff = 1f - distance / radius;
                    piece.Break(point, impulse.normalized * impulseStrength * Mathf.Lerp(0.25f, 1f, falloff));
                }
            }
        }
    }

    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class DestructiblePiece : MonoBehaviour
    {
        private BreakableStructure owner;
        private Rigidbody body;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private Vector3 originalScale;
        private bool broken;
        private float resetAt;

        public bool IsBroken => broken;

        public void Initialize(BreakableStructure structure, Rigidbody rb)
        {
            owner = structure;
            body = rb;
            originalPosition = transform.position;
            originalRotation = transform.rotation;
            originalScale = transform.localScale;
        }

        public void ApplyBulletImpact(Vector3 point, Vector3 impulse)
        {
            if (owner != null) owner.ApplyImpact(point, impulse);
            else Break(point, impulse);
        }

        public void Break(Vector3 point, Vector3 impulse)
        {
            if (broken || body == null) return;
            broken = true;
            body.isKinematic = false;
            body.WakeUp();
            body.AddForceAtPosition(impulse, point, ForceMode.Impulse);
            body.AddExplosionForce(impulse.magnitude * 0.9f, point, 1.0f, 0.05f, ForceMode.Impulse);
            resetAt = Time.time + 16f;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (broken || body == null) return;
            if (collision.relativeVelocity.magnitude < 4.3f) return;
            ContactPoint contact = collision.GetContact(0);
            if (owner != null) owner.ApplyImpact(contact.point, collision.relativeVelocity * 0.42f);
            else Break(contact.point, collision.relativeVelocity * 0.5f);
        }

        private void Update()
        {
            if (!broken || Time.time < resetAt) return;
            ResetPiece();
        }

        private void ResetPiece()
        {
            broken = false;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            transform.position = originalPosition;
            transform.rotation = originalRotation;
            transform.localScale = originalScale;
        }
    }
}
