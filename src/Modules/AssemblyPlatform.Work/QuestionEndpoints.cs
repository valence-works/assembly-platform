using AssemblyPlatform.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace AssemblyPlatform.Work;

internal sealed record QuestionResponse(Guid Id, Guid AgentId, string Text, string? Answer, DateTimeOffset AskedAt);

internal sealed record AnswerQuestionRequest(string Answer);

internal sealed record QuestionAddress(Guid OrganizationId, Guid OutcomeId, Guid Id);

/// <summary>What agents ask the founder, and the answers.</summary>
internal static class QuestionEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var questions = endpoints
            .MapGroup("api/organizations/{organizationId:guid}/outcomes/{outcomeId:guid}/questions")
            .WithTags("Work");
        questions.MapGet("", ListAsync).WithName("listQuestions");
        questions.MapPut("{id:guid}/answer", AnswerAsync).WithName("answerQuestion");
    }

    private static async Task<Ok<List<QuestionResponse>>> ListAsync(
        Guid organizationId,
        Guid outcomeId,
        [FromServices] WorkDbContext database,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.Questions
            .Where(question => question.OutcomeId == outcomeId)
            .Where(_ => database.Outcomes.Any(o => o.Id == outcomeId && o.OrganizationId == organizationId))
            .OrderBy(question => question.AskedAt)
            .Select(question => new QuestionResponse(
                question.Id, question.AskedBy, question.Text, question.Answer, question.AskedAt))
            .ToListAsync(cancellationToken));

    private static async Task<Results<NoContent, NotFound, ValidationProblem, Conflict>> AnswerAsync(
        [AsParameters] QuestionAddress address,
        AnswerQuestionRequest request,
        [FromServices] WorkDbContext database,
        [FromServices] Questions questions,
        CancellationToken cancellationToken)
    {
        var answer = request.Answer.Trim();
        if (!TextColumn.Accepts(answer, Question.MaximumTextLength))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["answer"] = [$"Answer in 1 to {Question.MaximumTextLength} characters."],
            });
        }

        var outcome = await database.Outcomes
            .AsNoTracking()
            .Where(o => o.Id == address.OutcomeId && o.OrganizationId == address.OrganizationId)
            .Where(o => database.Questions.Any(question => question.Id == address.Id && question.OutcomeId == o.Id))
            .SingleOrDefaultAsync(cancellationToken);
        if (outcome is null)
        {
            return TypedResults.NotFound();
        }

        return await questions.AnswerAsync(outcome, address.Id, answer, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.Conflict();
    }
}
