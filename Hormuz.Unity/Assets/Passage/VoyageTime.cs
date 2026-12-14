using System;
using UnityEngine;

namespace Passage
{
    // Civil time throughout the game uses a fixed UTC+04:00 offset.
    public sealed class VoyageTime
    {
        public DateTime Departure { get; private set; } = new DateTime(2026, 6, 21, 8, 0, 0);
        public DateTime Draft { get; private set; }
        public int Field { get; private set; }

        public DateTime At(int steps) => Departure.AddTicks(steps * TimeSpan.TicksPerSecond / PassageRun.StepsPerSecond);
        public void Begin() { Draft = Departure; Field = 0; }
        public void Select(int delta) => Field = (Field + delta + 5) % 5;
        public void Apply() => Departure = Draft;

        public void Adjust(int delta)
        {
            var next = Field switch
            {
                0 => Draft.AddYears(delta),
                1 => Draft.AddMonths(delta),
                2 => Draft.AddDays(delta),
                3 => Draft.AddHours(delta),
                _ => Draft.AddMinutes(delta)
            };
            if (next.Year >= 1900 && next.Year <= 2099) Draft = next;
        }

        // Stylised solar path at the projection centre. Axes are east, up, north.
        public static Vector3 Sun(DateTime time)
        {
            const float latitude = 26.4f * Mathf.Deg2Rad;
            float declination = 23.44f * Mathf.Deg2Rad * Mathf.Sin((time.DayOfYear - 81) * 2 * Mathf.PI / 365.25f);
            float hour = ((float)time.TimeOfDay.TotalHours * 15 - 180 + 56.32f - 60) * Mathf.Deg2Rad;
            float horizontal = Mathf.Cos(declination) * Mathf.Cos(hour);
            float polar = Mathf.Sin(declination);
            return new Vector3(-Mathf.Cos(declination) * Mathf.Sin(hour),
                horizontal * Mathf.Cos(latitude) + polar * Mathf.Sin(latitude),
                polar * Mathf.Cos(latitude) - horizontal * Mathf.Sin(latitude));
        }
    }
}
