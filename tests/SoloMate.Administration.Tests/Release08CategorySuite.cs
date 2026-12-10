using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Administration.Policies;

namespace SoloMate.Administration.Tests;

internal static class Release08CategorySuite
{
    private static int passed;

    private static void Check(bool condition, string name)
    {
        if (!condition)
            throw new InvalidOperationException("Failed: " + name);

        passed++;
        Console.WriteLine("PASS " + name);
    }

    private static async Task ExpectAsync(
        Func<Task> action, AdminFailure expected, string name)
    {
        try
        {
            await action();
        }
        catch (AdminRequestException ex)
            when (ex.Failure == expected)
        {
            Check(true, name);
            return;
        }

        throw new InvalidOperationException(
            "Expected " + expected + ": " + name);
    }

    internal static async Task RunAsync()
    {
        passed = 0;

        using var fixture = new Release08Fixture();
        using var coordinator = await fixture.OpenAsync();

        await Release08Target.LockRunAsync(coordinator.Db);
        await Release08Target.VerifyBaselineAsync(coordinator.Db);

        var run = Guid.NewGuid().ToString("N");
        var prefix = "j39c-" + run;

        var approved = prefix + "-approved";
        var denied = prefix + "-denied";
        var safety = prefix + "-safety";
        var raceSlug = prefix + "-race";

        string[] slugs = [approved, denied, safety, raceSlug];

        var policy = new AdminCategoryPolicy([approved, safety]);

        User Account(string label, UserRole role,
            bool active = true, bool verified = true) => new()
        {
            Email = label + "-" + run + "@example.invalid",
            FullName = "Category test " + run,
            PasswordHash = fixture.PasswordHash,
            Role = role,
            IsActive = active,
            IsEmailVerified = verified
        };

        var admin = Account("admin", UserRole.SystemAdministrator);
        var traveler = Account("traveler", UserRole.Traveler);
        var provider = Account("provider", UserRole.ServiceProvider);

        var disabled = Account("disabled",
            UserRole.SystemAdministrator, active: false);

        var unverified = Account("unverified",
            UserRole.SystemAdministrator, verified: false);

        User[] users = [
            admin, traveler, provider, disabled, unverified
        ];

        var profile = new ProviderProfile
        {
            ProviderId = Guid.NewGuid(),
            OwnerUserId = provider.UserId,
            BusinessName = "Category fixture " + run,
            Status = "Draft"
        };

        var safetyCategory = new ServiceCategory
        {
            CategoryId = Guid.NewGuid(),
            Name = "Safety fixture " + run,
            Slug = safety,
            SafetyRuleCode = "TestSafetyRule",
            IsActive = false
        };

        var listingId = Guid.NewGuid();

        async Task<T> WithRepository<T>(
            Func<AdminCategoryRepository, Task<T>> action)
        {
            using var scope = await fixture.OpenAsync();

            return await action(
                new AdminCategoryRepository(scope.Db, policy));
        }

        try
        {
            Check(AdminCategoryPolicy.IsValidSlug("local-services"),
                "valid lowercase category slug");

            foreach (var slug in new[]
            {
                "", "LOCAL", "-local", "local-",
                "local--service", "local service",
                "local\n", new string('a', 101)
            })
            {
                Check(!AdminCategoryPolicy.IsValidSlug(slug),
                    "reject invalid slug");
            }

            var anyPolicy = new AdminCategoryPolicy([AdminCategoryPolicy.AnySlug]);
            Check(anyPolicy.CanActivate("brand-new-category", null),
                "wildcard lets admins activate a new category");
            Check(!anyPolicy.CanActivate("brand-new-category", "BLOCKED"),
                "wildcard still honours a safety rule");
            Check(!anyPolicy.CanActivate("Not A Slug", null),
                "wildcard still needs a valid slug");
            Check(!policy.CanActivate(denied, null),
                "without the wildcard only listed slugs activate");

            Check(!AdminCategoryPolicy.IsValidName("   "),
                "reject blank category name");

            Check(!AdminCategoryPolicy.IsValidName("bad\nname"),
                "reject control characters");

            Check(!AdminCategoryPolicy.IsValidName(
                new string('a', 101)),
                "reject excessive name length");

            Check(AdminCategoryPolicy.IsValidVersion(new byte[8]),
                "valid eight-byte rowversion");

            Check(!AdminCategoryPolicy.IsValidVersion(new byte[7]),
                "reject invalid rowversion length");

            Check(!new AdminCategoryPolicy([]).CanActivate(
                approved, null), "default deny activation");

            Check(!policy.CanActivate(denied, null),
                "unapproved slug activation denied");

            Check(!policy.CanActivate(safety, "TestSafetyRule"),
                "unapproved safety rule denied");

            using (var seed = await fixture.OpenAsync())
            {
                seed.Db.Users.AddRange(users);
                seed.Db.ProviderProfiles.Add(profile);
                seed.Db.ServiceCategories.Add(safetyCategory);

                await seed.Db.SaveChangesAsync();
            }

            var create = new AdminCategoryCreateRequest
            {
                Name = "  Category " + run + "  ",
                Slug = approved
            };

            foreach (var actor in new[]
            {
                traveler, provider, disabled, unverified
            })
            {
                await ExpectAsync(
                    () => WithRepository(r =>
                        r.CreateAsync(actor.UserId, create, default)),
                    AdminFailure.Forbidden,
                    "unauthorized category creation: " + actor.Email.Split('-')[0]);
            }

            var category = await WithRepository(r =>
                r.CreateAsync(admin.UserId, create, default));

            Check(!category.IsActive &&
                category.Slug == approved &&
                category.Name == create.Name.Trim() &&
                category.Version.Length == 8,
                "category created inactive with valid version");

            await ExpectAsync(
                () => WithRepository(r =>
                    r.CreateAsync(admin.UserId, create, default)),
                AdminFailure.Conflict,
                "duplicate category slug rejected");

            var inactive = await WithRepository(r =>
                r.ListAsync(admin.UserId, new AdminCategoryQuery
                {
                    Search = approved,
                    IsActive = false
                }, default));

            Check(inactive.TotalCount == 1 &&
                inactive.Items.Single().CategoryId == category.CategoryId,
                "category search and inactive filtering");

            var originalVersion = category.Version;

            category = await WithRepository(r =>
                r.UpdateAsync(admin.UserId, category.CategoryId,
                    new AdminCategoryUpdateRequest
                    {
                        Name = "Updated " + run,
                        ExpectedVersion = originalVersion
                    }, default));

            Check(category.Name == "Updated " + run &&
                category.Slug == approved &&
                !category.Version.SequenceEqual(originalVersion),
                "name updated; slug preserved; version advanced");

            await ExpectAsync(
                () => WithRepository(r =>
                    r.UpdateAsync(admin.UserId, category.CategoryId,
                        new AdminCategoryUpdateRequest
                        {
                            Name = "Stale edit",
                            ExpectedVersion = originalVersion
                        }, default)),
                AdminFailure.Conflict,
                "stale name update rejected");

            var blocked = await WithRepository(r =>
                r.CreateAsync(admin.UserId,
                    new AdminCategoryCreateRequest
                    {
                        Name = "Unapproved " + run,
                        Slug = denied
                    }, default));

            await ExpectAsync(
                () => WithRepository(r =>
                    r.SetStatusAsync(admin.UserId, blocked.CategoryId,
                        new AdminCategoryStatusRequest
                        {
                            IsActive = true,
                            ExpectedVersion = blocked.Version
                        }, default)),
                AdminFailure.Conflict,
                "unapproved category activation rejected");

            await ExpectAsync(
                () => WithRepository(r =>
                    r.SetStatusAsync(admin.UserId,
                        safetyCategory.CategoryId,
                        new AdminCategoryStatusRequest
                        {
                            IsActive = true,
                            ExpectedVersion = safetyCategory.RowVersion
                        }, default)),
                AdminFailure.Conflict,
                "safety-controlled category activation rejected");

            async Task<AdminCategoryDto> ChangeStatus(
                AdminCategoryDto current, bool active)
            {
                return await WithRepository(r =>
                    r.SetStatusAsync(admin.UserId, current.CategoryId,
                        new AdminCategoryStatusRequest
                        {
                            IsActive = active,
                            ExpectedVersion = current.Version
                        }, default));
            }

            category = await ChangeStatus(category, true);

            Check(category.IsActive,
                "allowlisted category activation succeeds");

            await ExpectAsync(
                () => ChangeStatus(category, true),
                AdminFailure.Conflict,
                "duplicate activation rejected");

            category = await ChangeStatus(category, false);

            Check(!category.IsActive,
                "category without listings can be deactivated");

            category = await ChangeStatus(category, true);

            Check(category.IsActive,
                "approved category can be reactivated");

            using (var seed = await fixture.OpenAsync())
            {
                seed.Db.ProviderListings.Add(new ProviderListing
                {
                    ListingId = listingId,
                    ProviderId = profile.ProviderId,
                    CategoryId = category.CategoryId,
                    ListingType = "Test",
                    Title = "Fixture " + run,
                    Status = "Draft"
                });

                await seed.Db.SaveChangesAsync();
            }

            await ExpectAsync(
                () => ChangeStatus(category, false),
                AdminFailure.Conflict,
                "linked listing prevents category deactivation");

            var competingVersion = category.Version;

            async Task<bool> CompetingUpdate(string label)
            {
                try
                {
                    await WithRepository(r =>
                        r.UpdateAsync(admin.UserId, category.CategoryId,
                            new AdminCategoryUpdateRequest
                            {
                                Name = label + run,
                                ExpectedVersion = competingVersion
                            }, default));

                    return true;
                }
                catch (AdminRequestException ex)
                    when (ex.Failure == AdminFailure.Conflict)
                {
                    return false;
                }
            }

            var contenders = await Task.WhenAll(
                CompetingUpdate("First "),
                CompetingUpdate("Second "));

            Check(contenders.Count(x => x) == 1,
                "same-version concurrent updates allow one winner");

            async Task<bool> CompetingCreate()
            {
                try
                {
                    await WithRepository(r =>
                        r.CreateAsync(admin.UserId,
                            new AdminCategoryCreateRequest
                            {
                                Name = "Concurrent " + run,
                                Slug = raceSlug
                            }, default));

                    return true;
                }
                catch (AdminRequestException ex)
                    when (ex.Failure == AdminFailure.Conflict)
                {
                    return false;
                }
            }

            var creations = await Task.WhenAll(
                CompetingCreate(), CompetingCreate());

            Check(creations.Count(x => x) == 1,
                "concurrent duplicate slug allows one winner");

            using (var read = await fixture.OpenAsync())
            {
                var db = read.Db;

                var persisted = await db.ServiceCategories
                    .AsNoTracking()
                    .SingleAsync(c => c.CategoryId == category.CategoryId);

                Check(persisted.IsActive &&
                    !persisted.RowVersion.SequenceEqual(competingVersion),
                    "winning category update persisted");

                Check(await db.ProviderListings.AnyAsync(l =>
                    l.ListingId == listingId &&
                    l.CategoryId == category.CategoryId &&
                    l.Status == "Draft"),
                    "linked listing preserved");

                Check(await db.ServiceCategories.CountAsync(c =>
                    c.Slug == raceSlug) == 1,
                    "unique slug persisted exactly once");

                var audits = await db.AdminAuditEvents.AsNoTracking()
                    .Where(e => e.TargetType == "ServiceCategory")
                    .ToListAsync();

                var mainAudits = audits.Where(e =>
                    e.TargetId == category.CategoryId).ToArray();

                Check(mainAudits.Length == 6,
                    "exactly six successful main category mutations audited");

                Check(mainAudits.Count(e =>
                    e.Action == "ServiceCategoryCreated") == 1 &&
                    mainAudits.Count(e =>
                        e.Action == "ServiceCategoryUpdated") == 2 &&
                    mainAudits.Count(e =>
                        e.Action == "ServiceCategoryActivated") == 2 &&
                    mainAudits.Count(e =>
                        e.Action == "ServiceCategoryDeactivated") == 1,
                    "correct category audit action history");

                Check(audits.Count == 8 &&
                    audits.All(e =>
                        e.ActorUserId == admin.UserId &&
                        e.TargetId.HasValue &&
                        e.CreatedAt.Offset == TimeSpan.Zero),
                    "audit actor, target and UTC integrity");

                Check(!audits.Any(e =>
                    e.TargetId == safetyCategory.CategoryId),
                    "rejected safety activation creates no audit");
            }
        }
        finally
        {
            using var cleanup = await fixture.OpenAsync();
            var db = cleanup.Db;

            await using (var tx =
                await db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable))
            {
                var ids = users.Select(u => u.UserId).ToArray();

                var storedUsers = await db.Users
                    .Where(u => ids.Contains(u.UserId))
                    .Select(u => new { u.UserId, u.Email })
                    .ToListAsync();

                if (storedUsers.Any(row =>
                    !users.Any(u =>
                        u.UserId == row.UserId &&
                        u.Email == row.Email)))
                    throw new InvalidOperationException(
                        "Unexpected fixture ownership.");

                var categoryIds = await db.ServiceCategories
                    .Where(c => slugs.Contains(c.Slug))
                    .Select(c => c.CategoryId)
                    .ToArrayAsync();

                await db.AdminAuditEvents.Where(e =>
                    e.ActorUserId == admin.UserId &&
                    e.TargetType == "ServiceCategory" &&
                    e.TargetId.HasValue &&
                    categoryIds.Contains(e.TargetId.Value))
                    .ExecuteDeleteAsync();

                await db.ProviderListings.Where(l =>
                    l.ListingId == listingId &&
                    l.ProviderId == profile.ProviderId &&
                    categoryIds.Contains(l.CategoryId))
                    .ExecuteDeleteAsync();

                await db.ProviderProfiles.Where(p =>
                    p.ProviderId == profile.ProviderId &&
                    p.OwnerUserId == provider.UserId)
                    .ExecuteDeleteAsync();

                await db.ServiceCategories
                    .Where(c => categoryIds.Contains(c.CategoryId) &&
                        slugs.Contains(c.Slug))
                    .ExecuteDeleteAsync();

                await db.Users
                    .Where(u => ids.Contains(u.UserId))
                    .ExecuteDeleteAsync();

                await tx.CommitAsync();
            }

            await Release08Target.VerifyBaselineAsync(db);

            Console.WriteLine(
                "PASS: Run-owned fixtures removed; empty Release 08 baseline restored.");
        }

        Console.WriteLine(
            $"CATEGORY POLICY AND SQL CHECKS PASSED: {passed}");
    }
}
