using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LetThereBeLight
{
    sealed class City
    {
        public string Name, Country, Code;
        public double Lat, Lon;
        public override string ToString() => Name == Country ? Name : Name + ", " + Country;
    }

    static partial class Cities
    {
        static readonly Lazy<List<City>> all = new Lazy<List<City>>(Read);
        public static List<City> All => all.Value;

        static List<City> Read()
        {
            var cities = new List<City>();
            foreach (string line in List.Split('\n'))
            {
                var country = line.Split('|');
                foreach (string place in country[2].Split(';'))
                {
                    var p = place.Split(',');
                    cities.Add(new City { Name = p[0], Country = country[1], Code = country[0], Lat = double.Parse(p[1], CultureInfo.InvariantCulture), Lon = double.Parse(p[2], CultureInfo.InvariantCulture) });
                }
            }
            return cities;
        }

        public static City Find(string name) => All.Find(c => c.ToString() == name);

        public static City Guess() => Guess(RegionInfo.CurrentRegion.TwoLetterISORegionName, TimeZoneInfo.Local.BaseUtcOffset, TimeZoneInfo.Local.DisplayName);

        // The region of Windows is often the United States in other countries, so a city must fit the time zone too.
        public static City Guess(string country, TimeSpan offset, string zone = "")
        {
            double middle = offset.TotalHours * 15;
            var here = All.Where(c => c.Code == country).ToList();
            const int wide = 20, far = 30;
            Func<City, double> off = c => Math.Abs(c.Lon - middle);
            bool small = here.Count > 0 && here.Max(c => c.Lon) - here.Min(c => c.Lon) < wide;
            return (small ? null : here.Find(c => off(c) <= 10))
                ?? here.Find(c => off(c) <= far)
                ?? All.Find(c => off(c) <= far && zone.Contains(c.Name))
                ?? All.OrderBy(off).First();
        }
    }

    struct SunTimes
    {
        public bool AlwaysUp, AlwaysDown;
        public int Rise, Set;

        public SunTimes NightFrom(int earliest)
        {
            var times = this;
            if (Rise < Set && Set < earliest) times.Set = earliest;
            return times;
        }
    }

    static class Sun
    {
        const double Rad = Math.PI / 180;

        public static SunTimes Chosen(DateTime day)
        {
            var times = On(day, Settings.City, TimeZoneInfo.Local);
            return Settings.NightWaits ? times.NightFrom(Settings.NightFrom) : times;
        }

        public static float Daylight(DateTime now, City city) => Daylight(now, On(now.Date, city, TimeZoneInfo.Local));

        public static float Daylight(DateTime now, SunTimes today)
        {
            return today.AlwaysUp ? 1 : today.AlwaysDown ? 0 : Auto.Daylight(now.TimeOfDay.TotalMinutes, today.Rise, today.Set);
        }

        // Times are minutes after midnight on this PC's clock. Method: NOAA solar calculator, which follows Meeus, Astronomical Algorithms.
        public static SunTimes On(DateTime day, City city, TimeZoneInfo zone)
        {
            double noon = 720 - 4 * city.Lon, rise = noon, set = noon;
            for (int i = 0; i < 3; i++)
            {
                double half = HalfDay(day, rise, city.Lat, out double early), other = HalfDay(day, set, city.Lat, out double late);
                if (double.IsNaN(half) || double.IsNaN(other))
                {
                    HalfDay(day, noon, city.Lat, out _, out double tilt);
                    bool up = tilt * city.Lat > 0;
                    return new SunTimes { AlwaysUp = up, AlwaysDown = !up };
                }
                rise = noon - early - half;
                set = noon - late + other;
            }
            return new SunTimes { Rise = Clock(day, rise, zone), Set = Clock(day, set, zone) };
        }

        static int Clock(DateTime day, double minutes, TimeZoneInfo zone)
        {
            var utc = DateTime.SpecifyKind(day, DateTimeKind.Utc).AddMinutes(minutes);
            return (int)Math.Round((utc + zone.GetUtcOffset(utc)).TimeOfDay.TotalMinutes) % 1440;
        }

        static double HalfDay(DateTime day, double minutes, double lat, out double ahead) => HalfDay(day, minutes, lat, out ahead, out _);

        // Half the length of the day in minutes, or NaN when the sun does not cross the horizon. "ahead" is how far a sundial runs ahead of a clock.
        static double HalfDay(DateTime day, double minutes, double lat, out double ahead, out double tilt)
        {
            double t = ((day - new DateTime(2000, 1, 1)).TotalDays - 0.5 + minutes / 1440) / 36525;
            double mean = 280.46646 + t * (36000.76983 + t * 0.0003032), anomaly = (357.52911 + t * (35999.05029 - 0.0001537 * t)) * Rad;
            double stretch = 0.016708634 - t * (0.000042037 + 0.0000001267 * t);
            double center = Math.Sin(anomaly) * (1.914602 - t * (0.004817 + 0.000014 * t)) + Math.Sin(2 * anomaly) * (0.019993 - 0.000101 * t) + Math.Sin(3 * anomaly) * 0.000289;
            double node = (125.04 - 1934.136 * t) * Rad;
            double seen = (mean + center - 0.00569 - 0.00478 * Math.Sin(node)) * Rad;
            double slant = (23.439291 - 0.0130042 * t + 0.00256 * Math.Cos(node)) * Rad;
            tilt = Math.Asin(Math.Sin(slant) * Math.Sin(seen));
            double y = Math.Pow(Math.Tan(slant / 2), 2), m = mean * Rad;
            ahead = 4 / Rad * (y * Math.Sin(2 * m) - 2 * stretch * Math.Sin(anomaly) + 4 * stretch * y * Math.Sin(anomaly) * Math.Cos(2 * m) - 0.5 * y * y * Math.Sin(4 * m) - 1.25 * stretch * stretch * Math.Sin(2 * anomaly));
            const double horizon = 90.833;
            return 4 / Rad * Math.Acos((Math.Cos(horizon * Rad) - Math.Sin(lat * Rad) * Math.Sin(tilt)) / (Math.Cos(lat * Rad) * Math.Cos(tilt)));
        }
    }
}
