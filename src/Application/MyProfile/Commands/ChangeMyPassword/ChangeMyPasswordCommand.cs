using Application.MyProfile.Dtos.Request;
using MediatR;

namespace Application.MyProfile.Commands.ChangeMyPassword;

public sealed record ChangeMyPasswordCommand(ChangeMyPasswordRequest Request) : IRequest;
