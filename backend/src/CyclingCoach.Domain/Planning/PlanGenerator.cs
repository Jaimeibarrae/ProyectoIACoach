namespace CyclingCoach.Domain.Planning;

public enum PlanGoal { Base, Ftp, Event }

public record PlanRequest(DateOnly StartDate, int Weeks, double HoursPerWeek, IReadOnlyList<DayOfWeek> Days, PlanGoal Goal, DateOnly? EventDate);
public record PlannedSession(DateOnly Date, int Week, WorkoutType Type, string Name, int Minutes);

/// <summary>Periodización determinista: bloques de 3 semanas de carga + 1 de descarga; con evento, la última semana es de puesta a punto.</summary>
public static class PlanGenerator
{
    public static List<PlannedSession> Generate(PlanRequest r)
    {
        var days = r.Days.Distinct().OrderBy(d => ((int)d + 6) % 7).ToList();     // lunes primero
        var sessions = new List<PlannedSession>();
        var monday = r.StartDate.AddDays(-(((int)r.StartDate.DayOfWeek + 6) % 7));

        for (int w = 0; w < r.Weeks; w++)
        {
            bool recovery = (w + 1) % 4 == 0 && w != r.Weeks - 1;
            bool taper = r.Goal == PlanGoal.Event && w == r.Weeks - 1;
            double factor = recovery ? 0.6 : taper ? 0.5 : 1.0 + 0.05 * (w % 4);        // progresión suave dentro del bloque
            double budget = r.HoursPerWeek * 60 * factor;

            // Reparto: la última jornada disponible (normalmente fin de semana) es la salida larga; la penúltima, la sesión clave.
            var plan = new List<(WorkoutType Type, double Weight)>();
            for (int i = 0; i < days.Count; i++)
            {
                bool isLong = i == days.Count - 1 && days.Count >= 2;
                bool isKey = i == days.Count - 2 && days.Count >= 3;
                bool isSecondKey = i == 0 && days.Count >= 5;
                plan.Add(isLong ? (WorkoutType.Endurance, 2.0)
                       : isKey ? (KeyType(r.Goal, w, recovery, taper), 1.3)
                       : isSecondKey ? (SecondKey(r.Goal, recovery || taper), 1.0)
                       : (recovery ? WorkoutType.Recovery : WorkoutType.Endurance, 1.0));
            }
            if (days.Count == 1) plan[0] = (WorkoutType.Endurance, 1.0);
            double totalWeight = plan.Sum(p => p.Weight);

            for (int i = 0; i < days.Count; i++)
            {
                var date = monday.AddDays(w * 7 + ((int)days[i] + 6) % 7);
                if (date < r.StartDate) continue;
                if (r.EventDate is { } ev && date > ev) continue;
                int minutes = (int)Math.Round(budget * plan[i].Weight / totalWeight / 5.0) * 5;
                minutes = Math.Clamp(minutes, plan[i].Type == WorkoutType.Recovery ? 30 : 40, 300);
                sessions.Add(new PlannedSession(date, w + 1, plan[i].Type, NameFor(plan[i].Type, i == days.Count - 1 && days.Count >= 2), minutes));
            }
        }
        if (r.EventDate is { } e && e >= r.StartDate && !sessions.Any(s => s.Date == e))
            sessions.Add(new PlannedSession(e, r.Weeks, WorkoutType.Race, "Evento objetivo", 120));
        return sessions.OrderBy(s => s.Date).ToList();
    }

    static WorkoutType KeyType(PlanGoal g, int week, bool recovery, bool taper)
    {
        if (recovery) return WorkoutType.Tempo;
        if (taper) return WorkoutType.Threshold;           // abrir piernas, volumen bajo
        return g switch
        {
            PlanGoal.Base => week < 4 ? WorkoutType.Tempo : WorkoutType.SweetSpot,
            PlanGoal.Ftp => week % 2 == 0 ? WorkoutType.SweetSpot : WorkoutType.Threshold,
            _ => week < 4 ? WorkoutType.SweetSpot : week % 2 == 0 ? WorkoutType.Threshold : WorkoutType.Vo2Max,
        };
    }

    static WorkoutType SecondKey(PlanGoal g, bool easy) => easy ? WorkoutType.Recovery : g == PlanGoal.Base ? WorkoutType.Tempo : WorkoutType.Endurance;

    static string NameFor(WorkoutType t, bool isLong) => t switch
    {
        WorkoutType.Recovery => "Rodaje de recuperación",
        WorkoutType.Endurance => isLong ? "Fondo largo" : "Resistencia base",
        WorkoutType.Tempo => "Tempo", WorkoutType.SweetSpot => "Sweet spot", WorkoutType.Threshold => "Umbral",
        WorkoutType.Vo2Max => "VO2max", WorkoutType.Race => "Evento objetivo", _ => "Descanso",
    };
}
