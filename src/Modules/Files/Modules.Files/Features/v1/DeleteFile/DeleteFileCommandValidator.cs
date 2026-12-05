using FluentValidation;
using GhaylFleet.Modules.Files.Contracts.v1.Commands;

namespace GhaylFleet.Modules.Files.Features.v1.DeleteFile;

public sealed class DeleteFileCommandValidator : AbstractValidator<DeleteFileCommand>
{
    public DeleteFileCommandValidator()
    {
        RuleFor(x => x.FileAssetId).NotEmpty();
    }
}
