namespace DocumentManagement.Application.DTOs.Pagination
{
    public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount);
}
