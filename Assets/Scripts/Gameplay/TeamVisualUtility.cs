using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Shared tinting for team-colored world meshes (castles, towers) and player bodies.
    /// </summary>
    public static class TeamVisualUtility
    {
        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorShaderId = Shader.PropertyToID("_Color");

        private static Material sharedUrpLitMaterial;

        public const string BlueTeamCastleName = "Castle 1";
        public const string RedTeamCastleName = "Castle 1 (1)";

        public static void ApplyTeamTintToHierarchy(Transform root, Color teamColor, float blendTowardTeam = 0.45f)
        {
            if (root == null)
            {
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || IsNetworkedDynamicObject(renderer.transform))
                {
                    continue;
                }

                ApplyTint(renderer, teamColor, blendTowardTeam);
            }
        }

        public static void ApplySolidTeamColor(Renderer renderer, Color teamColor)
        {
            if (renderer == null)
            {
                return;
            }

            ApplyTint(renderer, teamColor, 1f);
        }

        public static void EnsureUrpLitRenderer(Renderer renderer)
        {
            if (renderer == null)
            {
                return;
            }

            Material mat = renderer.sharedMaterial;
            if (mat != null && IsUrpShader(mat.shader))
            {
                return;
            }

            Material lit = GetSharedUrpLitMaterial();
            if (lit != null)
            {
                renderer.sharedMaterial = lit;
            }
        }

        private static Material GetSharedUrpLitMaterial()
        {
            if (sharedUrpLitMaterial != null)
            {
                return sharedUrpLitMaterial;
            }

            Shader urp = Shader.Find("Universal Render Pipeline/Lit");
            if (urp == null)
            {
                urp = Shader.Find("Universal Render Pipeline/Simple Lit");
            }

            if (urp == null)
            {
                return null;
            }

            sharedUrpLitMaterial = new Material(urp);
            if (sharedUrpLitMaterial.HasProperty(BaseColorShaderId))
            {
                sharedUrpLitMaterial.SetColor(BaseColorShaderId, Color.white);
            }

            return sharedUrpLitMaterial;
        }

        private static bool IsUrpShader(Shader shader)
        {
            if (shader == null)
            {
                return false;
            }

            string name = shader.name;
            if (string.IsNullOrEmpty(name) || name.Contains("InternalErrorShader"))
            {
                return false;
            }

            return name.StartsWith("Universal Render Pipeline");
        }

        public static Transform FindCastleRoot(string castleName)
        {
            GameObject castle = GameObject.Find(castleName);
            return castle != null ? castle.transform : null;
        }

        public static Transform FindFpsTowerUnderCastle(Transform castleRoot)
        {
            if (castleRoot == null)
            {
                return null;
            }

            for (int i = 0; i < castleRoot.childCount; i++)
            {
                Transform child = castleRoot.GetChild(i);
                if (child.name == "Tower")
                {
                    return child;
                }
            }

            return null;
        }

        public static bool TryGetTeamRooftopSpawnPose(int teamSlot, out Vector3 position, out Quaternion rotation)
        {
            Transform blueCastle = FindCastleRoot(BlueTeamCastleName);
            Transform redCastle = FindCastleRoot(RedTeamCastleName);
            Transform ownCastle = teamSlot == 0 ? blueCastle : redCastle;
            Transform opponentCastle = teamSlot == 0 ? redCastle : blueCastle;

            position = Vector3.zero;
            rotation = Quaternion.identity;

            if (ownCastle == null)
            {
                return false;
            }

            Transform tower = FindFpsTowerUnderCastle(ownCastle);
            if (tower == null)
            {
                position = ownCastle.position + Vector3.up * 19.85f;
            }
            else
            {
                position = GetTowerRooftopSpawnPosition(tower);
            }

            rotation = GetRooftopSpawnRotation(ownCastle, opponentCastle);
            return true;
        }

        public static Vector3 GetTowerRooftopSpawnPosition(Transform towerRoot, float fallbackHeightAboveRoot = 19.85f)
        {
            if (towerRoot == null)
            {
                return Vector3.zero;
            }

            Vector3 rooftop = towerRoot.position + Vector3.up * fallbackHeightAboveRoot;
            if (TryGetTowerWorldBounds(towerRoot, out Bounds bounds))
            {
                rooftop = new Vector3(bounds.center.x, bounds.max.y + 0.15f, bounds.center.z);
            }

            return SnapToWalkableSurface(rooftop, towerRoot);
        }

        private static bool TryGetTowerWorldBounds(Transform towerRoot, out Bounds bounds)
        {
            Collider[] colliders = towerRoot.GetComponentsInChildren<Collider>(true);
            if (colliders.Length > 0)
            {
                bounds = colliders[0].bounds;
                for (int i = 1; i < colliders.Length; i++)
                {
                    if (colliders[i] != null && !colliders[i].isTrigger)
                    {
                        bounds.Encapsulate(colliders[i].bounds);
                    }
                }

                return true;
            }

            Renderer[] renderers = towerRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                bounds = default;
                return false;
            }

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            return true;
        }

        private static Vector3 SnapToWalkableSurface(Vector3 rooftopCandidate, Transform towerRoot)
        {
            Vector3 rayOrigin = rooftopCandidate + Vector3.up * 6f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 20f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
            {
                if (towerRoot == null || hit.collider != null && hit.collider.transform.IsChildOf(towerRoot))
                {
                    return hit.point + Vector3.up * 0.35f;
                }
            }

            if (Physics.Raycast(rooftopCandidate + Vector3.up * 2f, Vector3.down, out RaycastHit nearHit, 8f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return nearHit.point + Vector3.up * 0.35f;
            }

            return rooftopCandidate + Vector3.up * 0.2f;
        }

        public static Quaternion GetRooftopSpawnRotation(Transform ownCastleRoot, Transform opponentCastleRoot)
        {
            Transform ownTower = FindFpsTowerUnderCastle(ownCastleRoot);
            if (ownCastleRoot == null || opponentCastleRoot == null)
            {
                return ownCastleRoot != null ? ownCastleRoot.rotation : Quaternion.identity;
            }

            Vector3 from = ownTower != null
                ? GetTowerRooftopSpawnPosition(ownTower)
                : ownCastleRoot.position;
            Vector3 to = opponentCastleRoot.position;
            Vector3 forward = to - from;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
            {
                forward = ownCastleRoot.forward;
            }

            return Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        public static void PlaceCastleRooftopPlayerSpawns(
            Transform spawnParent,
            Transform blueCastleRoot,
            Transform redCastleRoot)
        {
            if (spawnParent == null)
            {
                return;
            }

            while (spawnParent.childCount > LobbyLimits.MaxPlayers)
            {
                Transform extra = spawnParent.GetChild(spawnParent.childCount - 1);
                if (Application.isPlaying)
                {
                    Object.Destroy(extra.gameObject);
                }
#if UNITY_EDITOR
                else
                {
                    Object.DestroyImmediate(extra.gameObject);
                }
#endif
            }

            Transform[] castles = { blueCastleRoot, redCastleRoot };
            Transform[] opponents = { redCastleRoot, blueCastleRoot };
            for (int i = 0; i < LobbyLimits.MaxPlayers; i++)
            {
                Transform sp;
                if (i < spawnParent.childCount)
                {
                    sp = spawnParent.GetChild(i);
                }
                else
                {
                    var go = new GameObject($"PlayerSpawn_{i + 1}");
                    go.transform.SetParent(spawnParent);
                    sp = go.transform;
                }

                Transform castle = castles[i];
                Transform tower = FindFpsTowerUnderCastle(castle);
                if (tower != null)
                {
                    sp.position = GetTowerRooftopSpawnPosition(tower);
                }
                else if (castle != null)
                {
                    sp.position = castle.position + Vector3.up * 19.85f;
                }

                sp.rotation = GetRooftopSpawnRotation(castle, opponents[i]);
            }
        }

        private static bool IsNetworkedDynamicObject(Transform t)
        {
            return t.GetComponentInParent<NetworkObject>() != null;
        }

        private static void ApplyTint(Renderer renderer, Color teamColor, float blendTowardTeam)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);

            Color baseColor = Color.gray;
            Material mat = renderer.sharedMaterial;
            if (mat != null)
            {
                if (mat.HasProperty(BaseColorShaderId))
                {
                    baseColor = mat.GetColor(BaseColorShaderId);
                }
                else if (mat.HasProperty(ColorShaderId))
                {
                    baseColor = mat.GetColor(ColorShaderId);
                }
            }

            Color tinted = Color.Lerp(baseColor, teamColor, Mathf.Clamp01(blendTowardTeam));
            block.SetColor(BaseColorShaderId, tinted);
            block.SetColor(ColorShaderId, tinted);
            renderer.SetPropertyBlock(block);
        }
    }
}