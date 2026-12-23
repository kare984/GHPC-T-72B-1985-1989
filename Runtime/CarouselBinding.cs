using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.Weapons;
using GHPC.Weaponry;
using UnityEngine;
using DC = GHPC.Equipment.DestructibleComponent;
using Rack = GHPC.Weapons.AmmoRack;

namespace T72B1985Mod
{
    internal sealed partial class GameHitBinding
    {
        // Signed art IDs refer to the two source collections, NOT mounts.
        // Positive = body, negative = turret. Each pair is projectile, charge.
        // Use the authored Hull/Turret parent even for split spare storage.
        internal static readonly int[][] PartsByRack =
        {
            Enumerable.Range(1, 22).SelectMany(i => new[] { -i, i }).ToArray(),
            new[]
            {
                32,
                35,
                33,
                -41,
                34,
                36
            },
            new[]
            {
                24,
                23,
                29,
                30,
                26,
                45,
                -31,
                44,
                -26,
                43,
                -36,
                42,
                -37,
                41,
                -32,
                40,
                -27,
                39,
                -38,
                38,
                -39,
                37
            },
            new[]
            {
                -28,
                -30,
                -34,
                -33,
                -44,
                -45,
                -35,
                31
            },
            new[]
            {
                -23,
                -43,
                -24,
                25,
                -29,
                -25,
                -40,
                28,
                -42,
                27
            }
        };
        static string ArtName(int id) => "ammo_" + (id < 0 ? "turret_" : "body_") + Math.Abs(id).ToString("00") + "_xray";
        readonly List<Seat> seats = new List<Seat>(45);
        MainMagazine magazine;
        Transform hub;
        Quaternion rest;
        AmmoCarousel drive;
        float lastAngle = float.NaN;
        // The lower cage and the fixed upper lift share a renderer in the
        // export. Runs of connected islands in source triangle order alternate
        // fixed/moving. The mesh audit independently reconstructs these runs.
        static readonly int[] LoaderRuns =
        {
            2,
            2,
            8,
            72,
            493,
            929,
            808,
            240,
            48,
            82,
            231,
            24,
            224,
            161,
            341,
            1481,
            232,
            235
        };
        void SplitLift()
        {
            var top = view.InteriorArt["autoloader_xray"];
            var source = top.sharedMesh;
            int[] indices = source.triangles;
            int half = indices.Length / 2;
            if (LoaderRuns.Sum() * 3 != half)
                throw new InvalidDataException("1985 loader export changed");
            Mesh Portion(int part)
            {
                var subset = new List<int>(indices.Length);
                for (int side = 0; side < 2; side++)
                {
                    int start = side * half;
                    for (int i = 0; i < LoaderRuns.Length; i++)
                    {
                        int n = LoaderRuns[i] * 3;
                        if (i % 2 == part)
                            for (int t = 0; t < n; t++)
                                subset.Add(indices[start + t]);
                        start += n;
                    }
                }

                var result = UnityEngine.Object.Instantiate(source);
                generated.Add(result);
                result.name = source.name + (part == 0 ? " Lift" : " Cage");
                result.triangles = subset.ToArray();
                return result;
            }

            var go = new GameObject("autoloader_lower_xray")
            {
                layer = top.gameObject.layer
            };
            go.transform.SetParent(top.transform.parent, false);
            go.transform.localPosition = top.transform.localPosition;
            var bottom = go.AddComponent<MeshFilter>();
            bottom.sharedMesh = Portion(1);
            top.sharedMesh = Portion(0);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = top.GetComponent<MeshRenderer>().sharedMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            view.InteriorArt.Add(go.name, bottom);
        }

        void PrepareCarousel()
        {
            var art = view.InteriorArt;
            var rack = art["ammo_rack_body_xray"].transform;
            drive = magazine.Gun.Feed.Carousel;
            var axis = view.Rig["bone_turret"];
            var up = axis.basis * Vector3.up;
            rest = axis.basis;
            hub = new GameObject("1985 AZ").transform;
            hub.SetParent(rack.parent, false);
            // Recenter the export on the real tilted turret axis, independent
            // of the original donor rig and the suspension's vertical offset.
            hub.localPosition = axis.pivot + up * ((.778f - axis.pivot.y) / up.y);
            Spin();
            void RotateWithRing(Transform t, bool cage = false)
            {
                var inv = Quaternion.Euler(cage ? -1.05f : -.9f, 0, 0);
                var origin = cage ? new Vector3(.000675f, .786668f, .101437f) : new Vector3(-.000013f, .778f, .08897f);
                var offset = inv * (t.localPosition - origin);
                t.SetParent(hub, false);
                t.localPosition = offset + (cage ? Vector3.up * .008668f : Vector3.zero);
                t.localRotation = inv;
            }

            SplitLift();
            RotateWithRing(art["autoloader_lower_xray"].transform, true);
            RotateWithRing(rack);
            foreach (int id in PartsByRack[0])
                RotateWithRing(art[ArtName(id)].transform);
        }

        void Spin()
        {
            if (!drive || !drive.RotationTransform || !hub)
                return;
            float angle = drive.RotationTransform.localEulerAngles.y;
            if (angle == lastAngle)
                return;
            hub.localRotation = rest * Quaternion.Euler(0, angle, 0);
            lastAngle = angle;
        }

        sealed class Seat
        {
            internal Rack rack;
            internal int index;
            internal Channel round, charge;
            internal MeshRenderer body, bag;
            AmmoStoredVisual current;
            bool initialized;
            internal Vector3 roundCenter, chargeCenter;
            // In GHPC a cluster tests distance between the FlammableItems, not
            // just between their colliders. Keep the inert, masked model roots
            // in their own slots and put the live fire sources at OUR centers.
            static void Follow(Channel ch, Transform root, MeshRenderer art, Vector3 center)
            {
                var item = ch.target;
                if (!item || !root)
                    return;
                // A freshly restowed component sets its own collider in Start.
                // Restore this slot's collision reference once that has happened.
                if (item.ComponentCollision != ch.hit)
                    item.ComponentCollision = ch.hit;
                Vector3 delta = art.transform.TransformPoint(center) - item.transform.position;
                if (delta.sqrMagnitude > 1e-8f)
                    root.position += delta;
            }

            internal void Align()
            {
                if (!current)
                    return;
                Follow(round, current.transform, body, roundCenter);
                Follow(charge, current.ChargeVisual, bag, chargeCenter);
            }

            internal void Bind()
            {
                if (!rack)
                    return;
                var slot = rack.VisualSlots[index];
                AmmoStoredVisual next = null;
                for (int i = 0; slot && i < slot.childCount; i++)
                {
                    var v = slot.GetChild(i).GetComponent<AmmoStoredVisual>();
                    if (v && !v.Hidden && v.AmmoType != null && v.ChargeVisual)
                    {
                        next = v;
                        break;
                    }
                }

                if (initialized && ReferenceEquals(current, next))
                    return;
                current = next;
                initialized = true;
                DC projectile = null, propellant = null;
                if (next)
                {
                    projectile = next.GetComponentInChildren<DC>(true);
                    propellant = next.ChargeVisual.GetComponentInChildren<DC>(true);
                    if (!projectile || !propellant || projectile == propellant)
                        throw new InvalidDataException("Unpaired 1985 round in " + rack.name + " #" + index);
                }

                round.Connect(projectile);
                charge.Connect(propellant);
                body.enabled = bag.enabled = next != null;
                Align();
            }
        }

        bool reviewing;
        void Review(LoadoutSnapshot pose)
        {
            // A saved review can come from an older rack layout. Missing
            // entries are empty, never index them using a different capacity.
            var rows = pose.AllVisibleRounds;
            int k = 0;
            for (int r = 0; r < PartsByRack.Length; r++)
            {
                var row = r < rows.Length ? rows[r] : null;
                for (int i = 0; i < PartsByRack[r].Length / 2; i++)
                {
                    var s = seats[k++];
                    s.body.enabled = s.bag.enabled = row != null && i < row.Length && row[i].AmmoVisualModel != null;
                }
            }

            reviewing = true;
        }

        void EndReview()
        {
            if (!reviewing || GHPC.AarController.InAar)
                return;
            foreach (var seat in seats)
                seat.body.enabled = seat.bag.enabled = seat.round.target != null;
            reviewing = false;
        }

        void BindSeats()
        {
            var parts = PartsByRack.SelectMany(a => a);
            if (parts.Distinct().Count() != 90 || parts.Count() != 90)
                throw new InvalidDataException("Duplicate 1985 cassette part");
            for (int r = 0; r < PartsByRack.Length; r++)
            {
                var rack = magazine.Racks[r];
                int[] ids = PartsByRack[r];
                if (rack.VisualSlots.Count * 2 != ids.Length)
                    throw new InvalidDataException(rack.name);
                for (int i = 0; i < ids.Length / 2; i++)
                {
                    var body = view.InteriorArt[ArtName(ids[2 * i])];
                    var bag = view.InteriorArt[ArtName(ids[2 * i + 1])];
                    if (body.sharedMesh.triangles.Length <= 44 * 6 || bag.sharedMesh.triangles.Length != 44 * 6)
                        throw new InvalidDataException(body.name + " / " + bag.name);
                    var seat = new Seat
                    {
                        rack = rack,
                        index = i,
                        round = MeshZone(body, true),
                        charge = MeshZone(bag, true),
                        roundCenter = body.sharedMesh.bounds.center,
                        chargeCenter = bag.sharedMesh.bounds.center,
                        body = body.GetComponent<MeshRenderer>(),
                        bag = bag.GetComponent<MeshRenderer>()
                    };
                    seats.Add(seat);
                    seat.Bind();
                }

                rack.AmmoSetupChanged += StockChanged;
            }

            magazine.Review += Review;
        }

        void StockChanged()
        {
            // Update on the same inventory event as GHPC. This also covers
            // restow, ignition, empty loads and losing a selected cassette.
            foreach (var seat in seats)
                seat.Bind();
        }

        void ReleaseSeats()
        {
            if (magazine)
                magazine.Review -= Review;
            if (magazine && magazine.Racks != null)
                foreach (var rack in magazine.Racks)
                    if (rack)
                        rack.AmmoSetupChanged -= StockChanged;
            seats.Clear();
        }
    }
}
