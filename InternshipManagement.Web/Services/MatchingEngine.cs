namespace InternshipManagement.Web.Services;

public record MatchInput(Dictionary<ulong,ulong[]> Preferences,Dictionary<ulong,ulong[]> Priorities,
    Dictionary<ulong,int> Capacity,Dictionary<ulong,ulong> Locked,ulong[] Order);
public record MatchResult(Dictionary<ulong,ulong> Pairs, int FirstChoices, List<string> Blocking);
public static class MatchingEngine
{
    public static MatchResult Run(MatchInput data,bool serial)
    {
        var (prefs,priorities,capacity,locked,order)=data;
        var pairs=new Dictionary<ulong,ulong>(locked);
        if(order.Distinct().Count()!=order.Length || !order.Order().SequenceEqual(prefs.Keys.Order()) ||
            locked.Any(p=>!prefs.TryGetValue(p.Key,out var pref)|| !pref.Contains(p.Value)) ||
            prefs.Any(p=>p.Value.Distinct().Count()!=p.Value.Length || p.Value.Any(l=>!capacity.ContainsKey(l))) ||
            capacity.Any(c=>c.Value<0 || locked.Values.Count(l=>l==c.Key)>c.Value ||
                !priorities.TryGetValue(c.Key,out var ranking)|| !ranking.Order().SequenceEqual(order.Order())))
            throw new InvalidDataException("Kiểm tra danh sách ưu tiên, cặp khóa và hạn mức.");
        var ranks=priorities.ToDictionary(x=>x.Key,x=>x.Value.Select((s,i)=>(s,i)).ToDictionary(y=>y.s,y=>y.i));
        var remaining=order.ToDictionary(s=>s,s=>new Queue<ulong>(prefs[s]));
        var queue=new Queue<ulong>(order.Where(s=>!locked.ContainsKey(s)));
        ulong? Worst(ulong l)=>pairs.Where(p=>p.Value==l&&!locked.ContainsKey(p.Key))
            .OrderByDescending(p=>ranks[l][p.Key]).Select(p=>(ulong?)p.Key).FirstOrDefault();
        bool Vacancy(ulong l)=>pairs.Values.Count(x=>x==l)<capacity[l];
        while(queue.TryDequeue(out var s)){
            while(remaining[s].TryDequeue(out var l)){
                if(!Vacancy(l)){
                    if(serial || Worst(l) is not ulong other || ranks[l][other]<ranks[l][s])continue;
                    pairs.Remove(other);queue.Enqueue(other);
                }
                pairs[s]=l;break;
            }
        }
        var blocking=new List<string>();
        foreach(var s in order.Where(s=>!locked.ContainsKey(s)))
            foreach(var l in prefs[s].TakeWhile(l=>!pairs.TryGetValue(s,out var match)||l!=match))
                if(Vacancy(l)||Worst(l) is ulong w && ranks[l][s]<ranks[l][w])blocking.Add($"{s} → {l}");
        return new(pairs,pairs.Count(p=>prefs[p.Key].FirstOrDefault()==p.Value),blocking);
    }
}
