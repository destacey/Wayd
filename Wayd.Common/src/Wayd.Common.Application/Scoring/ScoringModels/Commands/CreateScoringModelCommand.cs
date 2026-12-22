using Wayd.Common.Domain.Scoring;
using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

/// <summary>Creates a scoring model: a family with its version 1 as a proposed draft. Returns the family's id.</summary>
public sealed record CreateScoringModelCommand(
    string Name,
    string Description,
    List<CreateScoringModelCommand.ScaleInput>? Scales,
    List<CreateScoringModelCommand.CriterionInput>? Criteria,
    List<CreateScoringModelCommand.OutputInput>? Outputs)
    : ICommand<Guid>
{
    /// <summary>A rating scale to create with the model, which criteria can be rated against.</summary>
    /// <param name="Name">The scale's name, such as Fibonacci or Impact; required, at most 64 characters, and unique within the model. Criteria refer to the scale by this name.</param>
    /// <param name="Levels">The scale's rating levels, in the order they are listed.</param>
    public sealed record ScaleInput(string Name, List<ScaleLevelInput> Levels);

    /// <summary>One rating level of a scale.</summary>
    /// <param name="Label">The label shown when choosing the level, such as Very High; required, at most 64 characters.</param>
    /// <param name="Value">The number a rating at this level contributes to the criterion's token in formulas.</param>
    public sealed record ScaleLevelInput(string Label, decimal Value);

    /// <summary>A criterion to create with the model: one input that items are rated on.</summary>
    /// <param name="Name">The criterion's name, such as Business Value; required, at most 128 characters.</param>
    /// <param name="Token">Short identifier formulas use to refer to the criterion's rating, such as BV: a letter or underscore followed by letters, digits or underscores, at most 32 characters, and unique within the model across criteria and outputs.</param>
    /// <param name="Description">What the criterion measures; optional, at most 1024 characters.</param>
    /// <param name="Weight">Optional weight, kept for reference only: the outputs' formulas, not weights, decide the score.</param>
    /// <param name="ScaleName">Name of one of the <c>scales</c> the criterion is rated against, matched ignoring case. Null, or a name that matches no scale, means the criterion is rated by entering a number.</param>
    public sealed record CriterionInput(string Name, string Token, string? Description, decimal? Weight, string? ScaleName);

    /// <summary>An output to create with the model: a value computed by a formula.</summary>
    /// <param name="Name">The output's name, such as Cost of Delay; required, at most 128 characters.</param>
    /// <param name="Token">Short identifier later outputs' formulas use to refer to this output, such as CoD: a letter or underscore followed by letters, digits or underscores, at most 32 characters, and unique within the model across criteria and outputs.</param>
    /// <param name="Formula">Arithmetic expression over criterion tokens and the tokens of outputs listed before this one, such as (BV + TC) / JS; required, at most 1000 characters. Function calls are not allowed.</param>
    /// <param name="IsPrimary">Whether this output is the model's score. A model has exactly one primary output; when none is marked, the first output becomes primary.</param>
    public sealed record OutputInput(string Name, string Token, string Formula, bool IsPrimary);
}

public sealed class CreateScoringModelCommandValidator : AbstractValidator<CreateScoringModelCommand>
{
    public CreateScoringModelCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(1024);

        RuleForEach(x => x.Criteria).ChildRules(criterion =>
        {
            criterion.RuleFor(c => c.Name)
                .NotEmpty()
                .MaximumLength(128);

            criterion.RuleFor(c => c.Token)
                .NotEmpty()
                .MaximumLength(ScoringToken.MaxLength)
                .Must(ScoringToken.IsValid)
                .WithMessage("'{PropertyValue}' is not a valid token.");

            criterion.RuleFor(c => c.Description)
                .MaximumLength(1024);
        });

        RuleForEach(x => x.Scales).ChildRules(scale =>
        {
            scale.RuleFor(s => s.Name)
                .NotEmpty()
                .MaximumLength(64);

            scale.RuleForEach(s => s.Levels).ChildRules(level =>
            {
                level.RuleFor(l => l.Label)
                    .NotEmpty()
                    .MaximumLength(64);
            });
        });

        RuleForEach(x => x.Outputs).ChildRules(output =>
        {
            output.RuleFor(o => o.Name)
                .NotEmpty()
                .MaximumLength(128);

            output.RuleFor(o => o.Token)
                .NotEmpty()
                .MaximumLength(ScoringToken.MaxLength)
                .Must(ScoringToken.IsValid)
                .WithMessage("'{PropertyValue}' is not a valid token.");

            output.RuleFor(o => o.Formula)
                .NotEmpty()
                .MaximumLength(ScoringFormulaEvaluator.MaxFormulaLength)
                .Must(ScoringFormulaEvaluator.IsWithinMaxNestingDepth)
                .WithMessage($"Formula must not nest parentheses more than {ScoringFormulaEvaluator.MaxNestingDepth} levels deep.");
        });
    }
}

public sealed class CreateScoringModelCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<CreateScoringModelCommandHandler> logger)
    : ICommandHandler<CreateScoringModelCommand, Guid>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<CreateScoringModelCommandHandler> _logger = logger;

    public async Task<Result<Guid>> Handle(CreateScoringModelCommand request, CancellationToken cancellationToken)
    {
        var scales = request.Scales?
            .Select(s => (s.Name, (IEnumerable<(string Label, decimal Value)>)s.Levels
                .Select(l => (l.Label, l.Value))
                .ToList()))
            .ToList();

        var criteria = request.Criteria?
            .Select(c => (c.Name, c.Token, c.Description, c.Weight, c.ScaleName))
            .ToList();

        var outputs = request.Outputs?
            .Select(o => (o.Name, o.Token, o.Formula, o.IsPrimary))
            .ToList();

        var family = ScoringModelFamily.Create(
            request.Name,
            request.Description,
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            _dateTimeProvider.Now,
            scales,
            criteria,
            outputs);

        await _waydDbContext.ScoringModelFamilies.AddAsync(family, cancellationToken);
        await _waydDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Scoring Model {ScoringModelId} created.", family.Id);

        return Result.Success(family.Id);
    }
}
