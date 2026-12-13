using UnityEngine;
using UnityEngine.XR;

namespace BreakpointVR
{
    /// <summary>Spring-driven tracked hand with physical contact and joint-based grabbing.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class PhysicalHand : MonoBehaviour
    {
        private XRNode node;
        private Rigidbody body;
        private Collider handCollider;
        private Vector3 targetPosition;
        private Quaternion targetRotation;
        private FixedJoint grabJoint;
        private Rigidbody heldBody;
        private Collider[] ignoredColliders = new Collider[12];
        private int ignoredCount;
        private float previousGrip;
        private float previousTrigger;
        private bool previousReload;
        private bool hasPose;
        private const float GripPress = 0.68f;
        private const float GripRelease = 0.30f;

        public void Initialize(XRNode handNode, Rigidbody rb, Collider handCol, Color handColor)
        {
            node = handNode;
            body = rb;
            handCollider = handCol;
            targetPosition = transform.position;
            targetRotation = transform.rotation;
            hasPose = true;
        }

        public void SetTrackedPose(Vector3 position, Quaternion rotation)
        {
            targetPosition = position;
            targetRotation = rotation;
            hasPose = true;
        }

        public void ProcessInput(float grip, float trigger, bool reload)
        {
            if (grip > GripPress && previousGrip <= GripPress && heldBody == null)
                TryGrab();
            if (grip < GripRelease && previousGrip >= GripRelease && heldBody != null)
                Release();

            if (trigger > 0.72f && previousTrigger <= 0.72f)
            {
                GunWeapon weapon = heldBody != null ? heldBody.GetComponent<GunWeapon>() : null;
                if (weapon != null) weapon.Fire();
            }
            if (reload && !previousReload)
            {
                GunWeapon weapon = heldBody != null ? heldBody.GetComponent<GunWeapon>() : null;
                if (weapon != null) weapon.Reload();
            }

            previousGrip = grip;
            previousTrigger = trigger;
            previousReload = reload;
        }

        private void FixedUpdate()
        {
            if (!hasPose || body == null) return;
            Vector3 positionError = targetPosition - body.position;
            Vector3 force = positionError * 720f - body.velocity * 42f;
            float maxForce = 180f;
            if (force.sqrMagnitude > maxForce * maxForce) force = force.normalized * maxForce;
            body.AddForce(force, ForceMode.Force);

            Quaternion delta = targetRotation * Quaternion.Inverse(body.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (axis.sqrMagnitude > 0.001f)
            {
                Vector3 torque = axis.normalized * (angle * Mathf.Deg2Rad * 42f) - body.angularVelocity * 5f;
                body.AddTorque(Vector3.ClampMagnitude(torque, 55f), ForceMode.Force);
            }
        }

        private void TryGrab()
        {
            Collider[] hits = new Collider[18];
            int count = Physics.OverlapSphereNonAlloc(body.position, 0.19f, hits, ~0, QueryTriggerInteraction.Ignore);
            Rigidbody best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider hit = hits[i];
                if (hit == null || hit == handCollider) continue;
                Rigidbody candidate = hit.attachedRigidbody;
                if (candidate == null || candidate == body || candidate.isKinematic) continue;
                float distance = (candidate.worldCenterOfMass - body.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
            if (best == null) return;

            heldBody = best;
            grabJoint = gameObject.AddComponent<FixedJoint>();
            grabJoint.connectedBody = heldBody;
            grabJoint.autoConfigureConnectedAnchor = false;
            Vector3 grabPoint = body.position;
            grabJoint.anchor = transform.InverseTransformPoint(grabPoint);
            grabJoint.connectedAnchor = heldBody.transform.InverseTransformPoint(grabPoint);
            grabJoint.enableCollision = false;
            grabJoint.breakForce = 20000f;
            grabJoint.breakTorque = 20000f;

            Collider[] heldColliders = heldBody.GetComponentsInChildren<Collider>();
            ignoredCount = Mathf.Min(heldColliders.Length, ignoredColliders.Length);
            for (int i = 0; i < ignoredCount; i++)
            {
                ignoredColliders[i] = heldColliders[i];
                if (ignoredColliders[i] != null) Physics.IgnoreCollision(handCollider, ignoredColliders[i], true);
            }
        }

        public void Release()
        {
            if (heldBody == null) return;
            Rigidbody released = heldBody;
            if (grabJoint != null) Destroy(grabJoint);
            for (int i = 0; i < ignoredCount; i++)
            {
                if (ignoredColliders[i] != null) Physics.IgnoreCollision(handCollider, ignoredColliders[i], false);
                ignoredColliders[i] = null;
            }
            ignoredCount = 0;
            heldBody = null;
            grabJoint = null;
            released.velocity = body.velocity;
            released.angularVelocity = body.angularVelocity;
        }

        private void OnJointBreak(float breakForce)
        {
            heldBody = null;
            grabJoint = null;
            for (int i = 0; i < ignoredCount; i++)
            {
                if (ignoredColliders[i] != null) Physics.IgnoreCollision(handCollider, ignoredColliders[i], false);
                ignoredColliders[i] = null;
            }
            ignoredCount = 0;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude < 2.8f) return;
            NpcBodyPart part = collision.collider.GetComponentInParent<NpcBodyPart>();
            if (part != null)
            {
                ContactPoint contact = collision.GetContact(0);
                part.TakeHit(12f, contact.point, contact.normal, collision.relativeVelocity * 0.25f, true);
                BloodDecalPool.Spawn(contact.point, contact.normal, collision.collider.transform);
            }
        }
    }
}
