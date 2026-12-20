using LearnJwt.Api.Auth;
using LearnJwt.Api.Contracts;
using LearnJwt.Api.Data;
using LearnJwt.Api.Entities;
using LearnJwt.Api.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LearnJwt.Api.Controllers;

/// <summary>
/// Template for a tenant-owned resource. Notice there is no tenant code here at all:
/// the query filter hides other tenants' rows (another tenant's id gives 404, not 403,
/// so ids do not leak) and SaveChanges stamps TenantId on insert.
/// </summary>
[ApiController]
[Route("api/notes")]
public sealed class NotesController(AppDbContext db, TimeProvider time) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await db.Notes
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new { n.Id, n.Title, n.Body, n.CreatedByName, n.CreatedAt })
            .ToListAsync(ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var note = await db.Notes.FirstOrDefaultAsync(n => n.Id == id, ct)
            ?? throw new NotFoundException("Note not found.");
        return Ok(new { note.Id, note.Title, note.Body, note.CreatedByName, note.CreatedAt });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateNoteRequest request, CancellationToken ct)
    {
        var note = new Note
        {
            Id = Guid.NewGuid(),
            Title = request.Title,
            Body = request.Body,
            CreatedByUserId = User.FindFirst(AppClaimTypes.Subject)!.Value,
            CreatedByName = User.Identity?.Name ?? string.Empty,
            CreatedAt = time.GetUtcNow().UtcDateTime
            // TenantId: filled in by AppDbContext.SaveChanges from the token.
        };
        db.Notes.Add(note);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = note.Id },
            new { note.Id, note.Title, note.Body, note.CreatedByName, note.CreatedAt });
    }

    /// <summary>The author or a tenant Admin may delete.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var note = await db.Notes.FirstOrDefaultAsync(n => n.Id == id, ct)
            ?? throw new NotFoundException("Note not found.");

        if (note.CreatedByUserId != User.FindFirst(AppClaimTypes.Subject)?.Value && !User.IsInRole(Roles.Admin))
            throw new ForbiddenException("Only the author or an Admin can delete this note.");

        db.Notes.Remove(note);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
