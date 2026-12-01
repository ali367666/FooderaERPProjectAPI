using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.EmployeeLeaves.Dtos.Response;
using AutoMapper;
using MediatR;

namespace Application.EmployeeLeaves.Queries.GetEmployeeLeaves;

public class GetEmployeeLeavesQueryHandler : IRequestHandler<GetEmployeeLeavesQuery, List<EmployeeLeaveResponse>>
{
    private readonly IEmployeeLeaveRepository _leaves;
    private readonly IMapper _mapper;
    private readonly ICurrentUserService _currentUser;

    public GetEmployeeLeavesQueryHandler(
        IEmployeeLeaveRepository leaves, IMapper mapper, ICurrentUserService currentUser)
    {
        _leaves = leaves;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<List<EmployeeLeaveResponse>> Handle(GetEmployeeLeavesQuery query, CancellationToken ct)
        => _mapper.Map<List<EmployeeLeaveResponse>>(await _leaves.GetAllAsync(_currentUser.CompanyId, query.EmployeeId, ct));
}
