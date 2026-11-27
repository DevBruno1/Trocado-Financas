namespace Trocado.Core.Responses;

public class PagedResponse<TData> : Response<TData>
{
    public PagedResponse(TData? data, int totalCount, int currentPage = Configuration.DefaultPageNumber,
        int pageSize = Configuration.DefaultPageSize, int statusCode = Configuration.DefaultStatusCode,
        string? message = null) : base(data, statusCode, message)
    {
        CurrentPage = currentPage;
        PageSize = pageSize;
        TotalCount = totalCount;
    }

    public int CurrentPage { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }

    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
}