using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Server.Models;
using Server.Models.Enums;
using Server.Services.InterFaces;

namespace Server.Data.Interceptors
{
    public sealed class AuditSaveChangesInterceptor(ICurrentUserService currentUserService, TimeProvider clock)
        : SaveChangesInterceptor
    {
        /// <summary>Technical tables that hold no data a user works with.</summary>
        private static readonly HashSet<Type> NotAudited = [typeof(AuditLog), typeof(RefreshToken), typeof(DataProtectionKey)];

        private const string PatientIdProperty = nameof(Appointment.PatientId);

        /// <summary>A change seen before saving; the line is made after saving, when new records have their id.</summary>
        private sealed record PendingLine(EntityEntry Entry, AuditAction Action, string? EntityId, int? PatientId, string? Details);

        private CurrentUser? _user;
        private List<PendingLine>? _pending;
        private IDbContextTransaction? _ownTransaction;
        private bool _savingAuditLines;

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            if (Prepare(eventData.Context))
                _ownTransaction = eventData.Context!.Database.BeginTransaction();
            return result;
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Prepare(eventData.Context))
                _ownTransaction = await eventData.Context!.Database.BeginTransactionAsync(cancellationToken);
            return result;
        }

        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            if (_savingAuditLines || _pending is null)
                return result;

            var lines = AddAuditLines(eventData.Context!);
            try
            {
                _savingAuditLines = true;
                eventData.Context!.SaveChanges();
                _ownTransaction?.Commit();
            }
            catch
            {
                Detach(eventData.Context!, lines);
                throw;
            }
            finally
            {
                Reset();
            }
            return result;
        }

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (_savingAuditLines || _pending is null)
                return result;

            var lines = AddAuditLines(eventData.Context!);
            try
            {
                _savingAuditLines = true;
                await eventData.Context!.SaveChangesAsync(cancellationToken);
                if (_ownTransaction is not null)
                    await _ownTransaction.CommitAsync(cancellationToken);
            }
            catch
            {
                Detach(eventData.Context!, lines);
                throw;
            }
            finally
            {
                Reset();
            }
            return result;
        }

        // A failed or cancelled save rolls back the transaction this interceptor started (disposing it rolls back).
        // While the audit lines themselves are saved, SavedChanges handles the failure.

        public override void SaveChangesFailed(DbContextErrorEventData eventData)
        {
            if (!_savingAuditLines) Reset();
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            if (!_savingAuditLines) Reset();
            return Task.CompletedTask;
        }

        public override void SaveChangesCanceled(DbContextEventData eventData)
        {
            if (!_savingAuditLines) Reset();
        }

        public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
        {
            if (!_savingAuditLines) Reset();
            return Task.CompletedTask;
        }

        private bool Prepare(DbContext? context)
        {
            if (context is null || _savingAuditLines)
                return false;

            // SaveChanges calls the interceptor before it detects changes itself
            context.ChangeTracker.DetectChanges();

            if (context.ChangeTracker.Entries<AuditLog>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Regels in de audit trail kunnen niet worden gewijzigd of verwijderd.");

            _user = currentUserService.Get();
            if (_user is null)
                return false;

            var pending = context.ChangeTracker.Entries()
                .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                            && !NotAudited.Contains(e.Metadata.ClrType))
                .Select(e => e.State == EntityState.Added
                    // Added records get their id from the database; the key and patient are read after saving
                    ? new PendingLine(e, AuditAction.Toevoegen, null, null, null)
                    // Deleted records are detached after saving, so read them now
                    : new PendingLine(e, e.State == EntityState.Modified ? AuditAction.Wijzigen : AuditAction.Verwijderen,
                        KeyOf(e), PatientIdOf(e), ChangedFieldsOf(e)))
                .ToList();

            if (pending.Count == 0)
                return false;

            _pending = pending;
            return context.Database.CurrentTransaction is null;
        }

        /// <summary>Adds an audit line for every remembered change to the context and returns them.</summary>
        private List<AuditLog> AddAuditLines(DbContext context)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var lines = _pending!.Select(p => new AuditLog
            {
                Timestamp = now,
                UserId = _user!.UserId,
                UserEmail = _user.Email,
                UserRole = _user.Role,
                Action = p.Action,
                EntityType = Truncate(p.Entry.Metadata.DisplayName(), 100)!,
                EntityId = p.Action == AuditAction.Toevoegen ? KeyOf(p.Entry) : p.EntityId,
                PatientId = p.Action == AuditAction.Toevoegen ? PatientIdOf(p.Entry) : p.PatientId,
                Details = p.Details,
            }).ToList();

            context.Set<AuditLog>().AddRange(lines);
            return lines;
        }

        /// <summary>Removes unsaved audit lines from the context, so a later SaveChanges does not try them again.</summary>
        private static void Detach(DbContext context, List<AuditLog> lines)
        {
            foreach (var line in lines)
                context.Entry(line).State = EntityState.Detached;
        }

        private void Reset()
        {
            _ownTransaction?.Dispose();
            _ownTransaction = null;
            _pending = null;
            _user = null;
            _savingAuditLines = false;
        }

        /// <summary>The primary key of the record, for example <c>12</c>, or <c>KNO002</c> for a treatment code.</summary>
        private static string? KeyOf(EntityEntry entry)
        {
            var key = entry.Metadata.FindPrimaryKey();
            if (key is null) return null;
            return Truncate(string.Join(",", key.Properties.Select(p => entry.Property(p.Name).CurrentValue)), 100);
        }

        /// <summary>The patient the record belongs to: the patient itself, its <c>PatientId</c>, or the patient of a user.</summary>
        private static int? PatientIdOf(EntityEntry entry) => entry.Entity switch
        {
            Patient patient => patient.Id,
            User { PatientDetails: not null } user => user.PatientDetails.Id,
            _ => entry.Metadata.FindProperty(PatientIdProperty) is { } property
                ? entry.Property(property.Name).CurrentValue as int?
                : null,
        };

        /// <summary>The names of the changed fields. Never the values: those can be medical data.</summary>
        private static string? ChangedFieldsOf(EntityEntry entry)
        {
            if (entry.State != EntityState.Modified) return null;
            var names = entry.Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name).ToList();
            return names.Count == 0 ? null : Truncate("Gewijzigde velden: " + string.Join(", ", names), 1000);
        }

        private static string? Truncate(string? value, int maxLength) =>
            value is null || value.Length <= maxLength ? value : value[..maxLength];
    }
}
