using UnityEngine;

namespace BreakpointVR
{
    /// <summary>Lightweight physical enemy: connected rigidbody parts plus simple pursuit.</summary>
    public sealed class NpcController : MonoBehaviour
    {
        private Transform player;
        private Rigidbody pelvis;
        private Rigidbody chest;
        private float totalHealth = 190f;
        private bool alive = true;

        public bool IsAlive => alive;

        public void Initialize(Transform playerRoot, Vector3 spawnPosition)
        {
            player = playerRoot;
            transform.position = spawnPosition;
        }

        public void SetCoreBodies(Rigidbody pelvisBody, Rigidbody chestBody)
        {
            pelvis = pelvisBody;
            chest = chestBody;
        }

        public void ReceiveDamage(float amount)
        {
            if (!alive) return;
            totalHealth -= amount;
            if (totalHealth <= 0f)
            {
                alive = false;
                if (pelvis != null) pelvis.WakeUp();
                if (chest != null) chest.WakeUp();
            }
        }

        private void FixedUpdate()
        {
            if (!alive || player == null || pelvis == null) return;
            Vector3 toPlayer = player.position - pelvis.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            if (distance > 1.25f && distance < 15f)
            {
                Vector3 direction = toPlayer / Mathf.Max(0.001f, distance);
                pelvis.AddForce(direction * 19f, ForceMode.Force);
                if (chest != null) chest.AddForce(direction * 7f, ForceMode.Force);
            }

            // A modest upright controller keeps the NPC moving but still lets impacts topple it.
            Vector3 uprightError = Vector3.Cross(pelvis.transform.up, Vector3.up);
            pelvis.AddTorque(uprightError * 17f - pelvis.angularVelocity * 1.4f, ForceMode.Force);
            if (chest != null)
            {
                Vector3 chestError = Vector3.Cross(chest.transform.up, Vector3.up);
                chest.AddTorque(chestError * 8f - chest.angularVelocity * 0.9f, ForceMode.Force);
            }

        }
    }

    public sealed class NpcBodyPart : MonoBehaviour
    {
        private NpcController owner;
        private Rigidbody body;
        private float partHealth;
        private bool detached;

        public void Initialize(NpcController controller, Rigidbody rb, float health)
        {
            owner = controller;
            body = rb;
            partHealth = health;
        }

        public void TakeHit(float damage, Vector3 point, Vector3 normal, Vector3 impulse, bool melee)
        {
            if (body != null && !body.isKinematic)
                body.AddForceAtPosition(impulse, point, ForceMode.Impulse);
            if (owner != null) owner.ReceiveDamage(melee ? damage * 0.55f : damage);
            partHealth -= damage;
            if (partHealth <= 0f && !detached)
            {
                detached = true;
                ConfigurableJoint joint = GetComponent<ConfigurableJoint>();
                if (joint != null) Destroy(joint);
                FixedJoint fixedJoint = GetComponent<FixedJoint>();
                if (fixedJoint != null) Destroy(fixedJoint);
            }
        }
    }
}
