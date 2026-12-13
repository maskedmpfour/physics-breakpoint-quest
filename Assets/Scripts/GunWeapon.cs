using UnityEngine;

namespace BreakpointVR
{
    /// <summary>Physical, grabbable hitscan handgun. Recoil is applied to its rigidbody.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class GunWeapon : MonoBehaviour
    {
        private Rigidbody body;
        private Transform muzzle;
        private int magazineSize = 12;
        private int ammo;
        private float damage = 27f;
        private float nextShotTime;
        private string weaponName;
        private TextMesh ammoText;
        private GameObject muzzleFlash;
        private float flashTimer;

        public void Initialize(Rigidbody rb, Transform muzzleTransform, int magazine, float hitDamage, string displayName)
        {
            body = rb;
            muzzle = muzzleTransform;
            magazineSize = Mathf.Max(1, magazine);
            ammo = magazineSize;
            damage = hitDamage;
            weaponName = displayName;
            CreateAmmoDisplay();
            CreateMuzzleFlash();
        }

        private void CreateAmmoDisplay()
        {
            GameObject display = new GameObject("Ammo Counter");
            display.transform.SetParent(transform, false);
            display.transform.localPosition = new Vector3(0f, 0.13f, 0.20f);
            display.transform.localRotation = Quaternion.identity;
            display.transform.localScale = Vector3.one * 0.22f;
            ammoText = display.AddComponent<TextMesh>();
            ammoText.anchor = TextAnchor.MiddleCenter;
            ammoText.alignment = TextAlignment.Center;
            ammoText.fontSize = 40;
            ammoText.characterSize = 0.12f;
            ammoText.color = new Color(0.45f, 1f, 0.72f);
            ammoText.text = ammo.ToString();
            MeshRenderer renderer = ammoText.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void CreateMuzzleFlash()
        {
            muzzleFlash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            muzzleFlash.name = "Muzzle Flash";
            muzzleFlash.transform.SetParent(muzzle, false);
            muzzleFlash.transform.localPosition = Vector3.forward * 0.06f;
            muzzleFlash.transform.localScale = Vector3.one * 0.095f;
            Renderer r = muzzleFlash.GetComponent<Renderer>();
            Material flashMat = new Material(Shader.Find("Unlit/Color"));
            flashMat.color = new Color(1f, 0.72f, 0.18f);
            r.material = flashMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Collider c = muzzleFlash.GetComponent<Collider>();
            if (c != null) Destroy(c);
            muzzleFlash.SetActive(false);
        }

        private void Update()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f && muzzleFlash != null) muzzleFlash.SetActive(false);
            }
            if (ammoText != null && ammoText.text != ammo.ToString()) ammoText.text = ammo.ToString();
        }

        public void Fire()
        {
            if (Time.time < nextShotTime || ammo <= 0 || muzzle == null) return;
            nextShotTime = Time.time + 0.19f;
            ammo--;
            if (muzzleFlash != null)
            {
                muzzleFlash.SetActive(true);
                flashTimer = 0.045f;
            }
            body.AddForceAtPosition(-muzzle.forward * 3.1f, muzzle.position, ForceMode.Impulse);
            body.AddTorque(transform.right * Random.Range(-0.12f, 0.12f), ForceMode.Impulse);

            RaycastHit hit;
            if (Physics.Raycast(muzzle.position, muzzle.forward, out hit, 42f, ~0, QueryTriggerInteraction.Ignore))
            {
                NpcBodyPart npcPart = hit.collider.GetComponentInParent<NpcBodyPart>();
                if (npcPart != null)
                {
                    npcPart.TakeHit(damage, hit.point, hit.normal, muzzle.forward * 5.5f, false);
                    BloodDecalPool.Spawn(hit.point, hit.normal, hit.collider.transform);
                }
                else
                {
                    DestructiblePiece piece = hit.collider.GetComponent<DestructiblePiece>();
                    if (piece != null)
                    {
                        piece.ApplyBulletImpact(hit.point, muzzle.forward * 5.5f);
                    }
                    else
                    {
                        Rigidbody hitBody = hit.rigidbody;
                        if (hitBody != null && !hitBody.isKinematic)
                            hitBody.AddForceAtPosition(muzzle.forward * 5.5f, hit.point, ForceMode.Impulse);
                    }
                }
            }
        }

        public void Reload()
        {
            ammo = magazineSize;
        }
    }
}
