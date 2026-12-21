using MediatR;

namespace Application.Sync.Commands.FetchUpdate;

/// <summary>Restaurant's server: brings a newer release down; installing it is the nightly task's work.</summary>
public record FetchUpdateCommand : IRequest;
