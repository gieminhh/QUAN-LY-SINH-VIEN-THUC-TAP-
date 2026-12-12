using System.Security.Claims;
using InternshipManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Data;

public partial class ApplicationDbContext
{
    readonly IHttpContextAccessor? _http;
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var actor=_http?.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if(actor==null || !acceptAllChangesOnSuccess) return await base.SaveChangesAsync(acceptAllChangesOnSuccess,cancellationToken);
        var changes=ChangeTracker.Entries().Where(e=>e.State is EntityState.Modified or EntityState.Added or EntityState.Deleted &&
            e.Entity is not (ApplicationUser or AuditEvent or Notice) && e.Metadata.ClrType.Namespace==typeof(Campaign).Namespace)
            .Select(e=>new {Entry=e,Action=e.State.ToString(),Fields=string.Join(", ",e.Properties.Where(p=>p.IsModified || e.State!=EntityState.Modified).Select(p=>p.Metadata.Name))})
            .ToArray();
        if(changes.Length==0) return await base.SaveChangesAsync(true,cancellationToken);
        await using var tx=Database.CurrentTransaction==null?await Database.BeginTransactionAsync(cancellationToken):null;
        var ids=changes.Select(c=>c.Entry.Entity switch {
            AssignmentTask t=>t.AssignmentId,AssignmentMilestone m=>m.AssignmentId,ProgressReport r=>r.AssignmentId,
            GuidanceMeeting g=>g.AssignmentId,Evaluation e=>e.AssignmentId,Grade g=>g.AssignmentId,_=>0UL
        }).Where(id=>id!=0).Distinct().ToArray();
        if(ids.Length>0 && await StudentAssignments.AnyAsync(a=>ids.Contains(a.Id)&&a.Campaign!.Status!="OPEN",cancellationToken))
            throw new DbUpdateConcurrencyException("Đợt đã khóa.");
        var count=await base.SaveChangesAsync(true,cancellationToken);
        foreach(var item in changes)
        {
            var e=item.Entry;
            AuditEvents.Add(new AuditEvent{Actor=actor,Entity=e.Metadata.ClrType.Name,Action=item.Action,
                RecordKey=string.Join(",",e.Properties.Where(p=>p.Metadata.IsPrimaryKey()).Select(p=>p.CurrentValue)),
                Fields=item.Fields,CreatedAt=DateTime.UtcNow});
            if(e.Entity is StudentAssignment a && item.Action=="Added"){
                var uid=await StudentProfiles.Where(s=>s.Id==a.StudentProfileId).Select(s=>s.UserId).SingleAsync(cancellationToken);
                Notices.Add(new Notice{Recipient=uid,Dedup=$"assignment:{a.Id}",Message=$"Đã có kết quả phân công đợt #{a.CampaignId}. Xem Tiến độ và kết quả.",CreatedAt=DateTime.UtcNow});
            }
        }
        await base.SaveChangesAsync(true,cancellationToken);
        if(tx!=null)await tx.CommitAsync(cancellationToken);
        return count;
    }
}
