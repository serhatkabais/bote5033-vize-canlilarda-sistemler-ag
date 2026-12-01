using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuzafferHoca.AR
{
    /// <summary>
    /// Resources/ARModels altındaki yüksek detaylı Blender / NIH 3D anatomik ve botanik
    /// FBX modellerini yükler, aktif/pasif hiyerarşiden bağımsız olarak Mesh.bounds matrisiyle
    /// gerçek fiziksel boyuta (metre) ölçekleyip merkezler ve AR Stüdyo materyallerini uygular.
    /// </summary>
    public static class ARStudioModelLibrary
    {
        public static GameObject LoadPrefab(string assetName)
        {
            return Resources.Load<GameObject>($"ARModels/{assetName}");
        }

        public static Mesh ExtractSharedMesh(string assetName, string subNodeName)
        {
            var srcPrefab = LoadPrefab(assetName);
            if (srcPrefab == null) return null;

            Transform target = string.IsNullOrEmpty(subNodeName)
                ? srcPrefab.transform
                : FindChildRecursive(srcPrefab.transform, subNodeName);
            if (target == null) return null;

            var mf = target.GetComponentInChildren<MeshFilter>(true);
            return mf != null ? mf.sharedMesh : null;
        }

        /// <summary>
        /// Tek bir alt modeli (veya tüm FBX'i) klonlar, kendi yerel merkezine hizalar ve
        /// en büyük kenarını maxDimensionMeters olacak şekilde ölçekler.
        /// </summary>
        public static GameObject SpawnFitted(
            string assetName,
            string subNodeName,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            float maxDimensionMeters,
            Material overrideMaterial = null,
            bool addBoxCollider = false)
        {
            var srcPrefab = LoadPrefab(assetName);
            if (srcPrefab == null) return null;

            Transform targetSrc = srcPrefab.transform;
            if (!string.IsNullOrEmpty(subNodeName))
            {
                var found = FindChildRecursive(srcPrefab.transform, subNodeName);
                if (found == null) return null;
                targetSrc = found;
            }

            var wrapper = new GameObject(string.IsNullOrEmpty(subNodeName) ? assetName : subNodeName);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.localPosition = localPos;
            wrapper.transform.localRotation = localRot;

            var inst = UnityEngine.Object.Instantiate(targetSrc.gameObject, wrapper.transform, false);
            inst.name = "Mesh";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            if (TryComputeHierarchyBounds(wrapper.transform, out Bounds localBounds))
            {
                float maxDim = Mathf.Max(localBounds.size.x, Mathf.Max(localBounds.size.y, localBounds.size.z));
                if (maxDim > 1e-6f && maxDimensionMeters > 0f)
                {
                    float scaleFactor = maxDimensionMeters / maxDim;
                    inst.transform.localScale = Vector3.one * scaleFactor;
                    inst.transform.localPosition = -localBounds.center * scaleFactor;

                    if (addBoxCollider)
                    {
                        var bc = wrapper.AddComponent<BoxCollider>();
                        bc.center = Vector3.zero;
                        bc.size = localBounds.size * scaleFactor;
                    }
                }
            }

            if (overrideMaterial != null)
                AssignMaterialRecursive(inst, overrideMaterial);

            return wrapper;
        }

        /// <summary>
        /// Aynı anatomik koordinat uzayındaki çoklu organları (örn. Cerebrum + Cerebellum + Medulla + SpinalCord
        /// veya Uterus + Fallopian + Ovary veya BodyShell + Heart + Kidneys + Pancreas) birbirine göre
        /// milimetrik hizasını KORUYARAK tek bir montaj grubu halinde ölçekler.
        /// </summary>
        public static GameObject SpawnAlignedAssembly(
            string assetName,
            string[] includedSubNodes,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            float maxDimensionMeters,
            Func<string, Material> materialResolver,
            out Dictionary<string, GameObject> partsByName,
            bool bottomAlignY = false)
        {
            partsByName = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            var srcPrefab = LoadPrefab(assetName);
            if (srcPrefab == null) return null;

            var assemblyWrapper = new GameObject(assetName + "_Assembly");
            assemblyWrapper.transform.SetParent(parent, false);
            assemblyWrapper.transform.localPosition = localPos;
            assemblyWrapper.transform.localRotation = localRot;

            var alignPivot = new GameObject("AlignedParts").transform;
            alignPivot.SetParent(assemblyWrapper.transform, false);

            var filterSet = (includedSubNodes != null && includedSubNodes.Length > 0)
                ? new HashSet<string>(includedSubNodes, StringComparer.OrdinalIgnoreCase)
                : null;

            var mfs = srcPrefab.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in mfs)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string partName = mf.gameObject.name;
                if (filterSet != null && !filterSet.Contains(partName)) continue;

                var clone = UnityEngine.Object.Instantiate(mf.gameObject, alignPivot, false);
                clone.name = partName;

                // Kaynak prefab köküne göre bağıl dönüşümü koru
                Matrix4x4 rel = srcPrefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                clone.transform.localPosition = rel.GetColumn(3);
                clone.transform.localRotation = rel.rotation;
                clone.transform.localScale = rel.lossyScale;

                Material mat = materialResolver != null ? materialResolver(partName) : null;
                if (mat != null)
                    AssignMaterialRecursive(clone, mat);

                partsByName[partName] = clone;
            }

            if (partsByName.Count > 0 && TryComputeHierarchyBounds(assemblyWrapper.transform, out Bounds b))
            {
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 1e-6f && maxDimensionMeters > 0f)
                {
                    float s = maxDimensionMeters / maxDim;
                    alignPivot.localScale = Vector3.one * s;
                    if (bottomAlignY)
                        alignPivot.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
                    else
                        alignPivot.localPosition = -b.center * s;
                }
            }

            return assemblyWrapper;
        }

        /// <summary>
        /// Herhangi bir alt parçanın hedef referans Transform uzayındaki gerçek geometrik merkezini döndürür.
        /// Callout pinlerinin (AddPin) tam organ yüzeyine/merkezine oturması için kullanılır.
        /// </summary>
        public static Vector3 GetBoundsCenterInSpace(GameObject targetObj, Transform spaceRoot)
        {
            if (targetObj == null || spaceRoot == null) return Vector3.zero;
            if (TryComputeBoundsRelativeTo(targetObj.transform, spaceRoot, out Bounds b))
                return b.center;
            return spaceRoot.InverseTransformPoint(targetObj.transform.position);
        }

        public static Bounds GetBoundsInSpace(GameObject targetObj, Transform spaceRoot)
        {
            if (targetObj != null && spaceRoot != null && TryComputeBoundsRelativeTo(targetObj.transform, spaceRoot, out Bounds b))
                return b;
            return new Bounds(Vector3.zero, Vector3.one * 0.02f);
        }

        public static void AssignMaterialRecursive(GameObject root, Material mat, bool castShadows = true)
        {
            if (root == null || mat == null) return;
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in renderers)
            {
                int count = Mathf.Max(1, r.sharedMaterials != null ? r.sharedMaterials.Length : 1);
                var arr = new Material[count];
                for (int i = 0; i < count; i++) arr[i] = mat;
                r.sharedMaterials = arr;
                r.shadowCastingMode = castShadows
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
        }

        public static bool TryComputeHierarchyBounds(Transform root, out Bounds boundsInRootSpace)
        {
            return TryComputeBoundsRelativeTo(root, root, out boundsInRootSpace);
        }

        public static bool TryComputeBoundsRelativeTo(Transform subtree, Transform referenceSpace, out Bounds result)
        {
            result = default;
            if (subtree == null || referenceSpace == null) return false;

            var mfs = subtree.GetComponentsInChildren<MeshFilter>(true);
            bool hasAny = false;
            Matrix4x4 refWorldToLocal = referenceSpace.worldToLocalMatrix;

            foreach (var mf in mfs)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 toRef = refWorldToLocal * mf.transform.localToWorldMatrix;

                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int ix = -1; ix <= 1; ix += 2)
                {
                    for (int iy = -1; iy <= 1; iy += 2)
                    {
                        for (int iz = -1; iz <= 1; iz += 2)
                        {
                            Vector3 pt = toRef.MultiplyPoint3x4(c + new Vector3(e.x * ix, e.y * iy, e.z * iz));
                            if (!hasAny)
                            {
                                result = new Bounds(pt, Vector3.zero);
                                hasAny = true;
                            }
                            else
                            {
                                result.Encapsulate(pt);
                            }
                        }
                    }
                }
            }
            return hasAny;
        }

        /// <summary>
        /// Resources/ARPBRPrefabs altındaki gerçek PBR dokulu (Albedo + Normal + SSS) Sketchfab modelini
        /// kendi orijinal kaplama materyallerini KORUYARAK istenen fiziksel boyutta sahneye yerleştirir.
        /// </summary>
        public static GameObject SpawnSketchfabPBR(
            string sfAssetName,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            float maxDimensionMeters,
            bool bottomAlignY = false,
            bool addBoxCollider = false,
            string subNodeFilter = null)
        {
            var srcPrefab = Resources.Load<GameObject>($"ARPBRPrefabs/{sfAssetName}")
                         ?? Resources.Load<GameObject>($"ARModels/Sketchfab/{sfAssetName}");
            if (srcPrefab == null) return null;

            Transform targetSrc = srcPrefab.transform;
            if (!string.IsNullOrEmpty(subNodeFilter))
            {
                var found = FindChildRecursive(srcPrefab.transform, subNodeFilter);
                if (found != null) targetSrc = found;
            }

            var wrapper = new GameObject(sfAssetName);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.localPosition = localPos;
            wrapper.transform.localRotation = localRot;

            var inst = UnityEngine.Object.Instantiate(targetSrc.gameObject, wrapper.transform, false);
            inst.name = "PBRModel";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            if (TryComputeHierarchyBounds(wrapper.transform, out Bounds b))
            {
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 1e-6f && maxDimensionMeters > 0f)
                {
                    float s = maxDimensionMeters / maxDim;
                    inst.transform.localScale = Vector3.one * s;
                    if (bottomAlignY)
                        inst.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
                    else
                        inst.transform.localPosition = -b.center * s;

                    if (addBoxCollider)
                    {
                        var bc = wrapper.AddComponent<BoxCollider>();
                        bc.center = bottomAlignY
                            ? new Vector3(0f, (b.size.y * 0.5f) * s, 0f)
                            : Vector3.zero;
                        bc.size = b.size * s;
                    }
                }
            }

            var renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in renderers)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            return wrapper;
        }

        public static Transform FindChildRecursive(Transform root, string exactOrPartialName)
        {
            if (root == null) return null;
            foreach (Transform child in root)
            {
                if (string.Equals(child.name, exactOrPartialName, StringComparison.OrdinalIgnoreCase))
                    return child;
            }
            foreach (Transform child in root)
            {
                var sub = FindChildRecursive(child, exactOrPartialName);
                if (sub != null) return sub;
            }
            return null;
        }
    }
}
