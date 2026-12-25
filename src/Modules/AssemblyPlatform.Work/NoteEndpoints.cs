using AssemblyPlatform.Data;
using AssemblyPlatform.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace AssemblyPlatform.Work;

internal sealed record WriteNoteRequest(string Text);

internal sealed record NoteAddress(Guid OrganizationId, Guid ProjectId, Guid Id);

internal static class NoteEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapPut("api/organizations/{organizationId:guid}/projects/{projectId:guid}/notes/{id:guid}", WriteAsync)
            .WithTags("Work")
            .WithName("writeNote");

    private static async Task<Results<NoContent, NotFound, ValidationProblem, Conflict>> WriteAsync(
        [AsParameters] NoteAddress address,
        WriteNoteRequest request,
        [FromServices] IOrganizationDirectory organizations,
        [FromServices] WriteNote writeNote,
        CancellationToken cancellationToken)
    {
        var text = request.Text.Trim();
        if (!TextColumn.Accepts(text, Note.MaximumTextLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["text"] = [$"Write 1 to {Note.MaximumTextLength} characters."],
            });
        }

        if (!await organizations.HasProjectAsync(address.OrganizationId, address.ProjectId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var note = new Note { Id = address.Id, ProjectId = address.ProjectId, Text = text };
        return await writeNote.RunAsync(note, cancellationToken) == note
            ? TypedResults.NoContent()
            : TypedResults.Conflict();
    }
}

internal sealed class WriteNote(WorkDbContext database, DatabaseTransaction transaction, History history)
{
    /// <summary>Returns the note stored under this id, which on a repeat is the earlier one.</summary>
    public Task<Note> RunAsync(Note note, CancellationToken cancellationToken) =>
        transaction.RunExclusiveAsync(
            note.Id,
            async () =>
            {
                var existing = await database.Notes.FindAsync([note.Id], cancellationToken);
                if (existing is not null)
                {
                    return existing;
                }

                database.Add(note);
                history.AddNote(note);
                await database.SaveChangesAsync(cancellationToken);
                return note;
            },
            cancellationToken);
}
