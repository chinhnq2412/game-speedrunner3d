using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The room that the bolsters need beside the road: the ring through which the pads of each group swing, and the legs of its portals. They
    /// have no colliders, so the camera of a knock-out, which stands at the height of the pads and beside the deck, asks here.
    /// </summary>
    public sealed class SwingRoom
    {
        /// <summary>
        /// A leg of a portal, sr_swing_props.py: metres from the middle of the road, the height at which that is, its radius, and the degrees
        /// that it leans outwards.
        /// </summary>
        public const float LegAside = 9.4f, LegFoot = 0.6f, LegRadius = 0.42f, LegLeans = 7f;

        // Metres that stay free between a place and the pads, and before and behind the group.
        private const float Beside = 0.3f, BeyondEnds = 1.7f;

        // Metres from one portal of a group to the next.
        private const float PortalEvery = 12f;

        private static readonly float LeansBy = Mathf.Tan(LegLeans * Mathf.Deg2Rad);

        private readonly List<Group> _groups = new List<Group>();

        /// <summary>Reads the places of all bolsters.</summary>
        /// <param name="course">The road.</param>
        public SwingRoom(CourseMap course)
        {
            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                AreaId area = Road.Zone(zone);
                AreaData data = course.Data(area);
                SwingData swing = data?.swing;
                foreach (SwingGroupData group in swing?.groups ?? Array.Empty<SwingGroupData>())
                {
                    course.TryWidth(area, group.bolsters[0], out float middle, out _);
                    _groups.Add(new Group
                    {
                        From = course.ToWorld(area, group.from, middle),
                        To = course.ToWorld(area, group.to, middle),
                        Portals = Array.ConvertAll(PortalsOf(data, group), m => course.ToWorld(area, m, middle)),
                        Pivot = swing.pivot,
                        Reach = swing.arm + (0.5f * swing.thick)
                    });
                }
            }
        }

        /// <summary>
        /// Gives the places of the portals of a group: one at its start and one every 12 m, to the end of the open deck that begins with it. Where
        /// the deck is open before the group already, as in zone 9, the last one stands at the end of the group.
        /// </summary>
        /// <param name="data">The data of the zone.</param>
        /// <param name="group">A group of its bolsters.</param>
        /// <returns>Metres along the zone.</returns>
        public static float[] PortalsOf(AreaData data, SwingGroupData group)
        {
            PartData deck = Array.Find(data.parts, part => part.open && part.m[0] == group.from);
            float length = (deck != null ? deck.m[1] : group.to) - group.from;
            var portals = new float[Mathf.RoundToInt(length / PortalEvery) + 1];
            for (int i = 0; i < portals.Length; i++)
            {
                portals[i] = group.from + (length * i / (portals.Length - 1));
            }

            return portals;
        }

        /// <summary>Tells whether something may stand at a place for good: no pad and no arm comes there, and no leg stands there.</summary>
        /// <param name="place">World point.</param>
        /// <param name="radius">Metres that it takes up on each side.</param>
        /// <returns>True where it is free.</returns>
        public bool IsFree(Vector3 place, float radius)
        {
            foreach (Group group in _groups)
            {
                float z = place.z, ends = radius + BeyondEnds;
                if (z > group.From.Z - ends && z < group.To.Z + ends)
                {
                    float up = Mathf.Lerp(group.From.Y, group.To.Y, Mathf.InverseLerp(group.From.Z, group.To.Z, z)) + group.Pivot - place.y;
                    float aside = place.x - group.From.X;
                    if (Mathf.Sqrt((up * up) + (aside * aside)) < group.Reach + radius + Beside)
                    {
                        return false;
                    }
                }
            }

            return !IsLeg(place, radius);
        }

        /// <summary>Tells whether a leg of a portal stands at a place.</summary>
        /// <param name="place">World point.</param>
        /// <param name="radius">Metres that belong to the place on each side.</param>
        /// <returns>True where one stands.</returns>
        public bool IsLeg(Vector3 place, float radius)
        {
            foreach (Group group in _groups)
            {
                foreach (V3 portal in group.Portals)
                {
                    if (Mathf.Abs(place.z - portal.Z) < LegRadius + radius && BesideLeg(portal, place) < LegRadius + radius)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Tells whether a leg stands between two places.</summary>
        /// <param name="eye">World point of the camera.</param>
        /// <param name="target">World point at which it looks.</param>
        /// <returns>True when it hides the second one.</returns>
        public bool Hides(Vector3 eye, Vector3 target)
        {
            foreach (Group group in _groups)
            {
                foreach (V3 portal in group.Portals)
                {
                    bool between = eye.z < portal.Z != target.z < portal.Z;
                    if (between && BesideLeg(portal, Vector3.Lerp(eye, target, (portal.Z - eye.z) / (target.z - eye.z))) < LegRadius)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Metres across the road from a place to the nearer leg of a portal, at the height of the place.
        private static float BesideLeg(V3 portal, Vector3 place)
        {
            return Mathf.Abs(Mathf.Abs(place.x - portal.X) - LegAside - ((place.y - portal.Y - LegFoot) * LeansBy));
        }

        private sealed class Group
        {
            public V3 From, To;
            public V3[] Portals;
            public float Pivot, Reach;
        }
    }
}
