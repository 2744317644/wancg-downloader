namespace WnacgDownloader;

public interface ISearchablePage
{
    void ApplySearch(string query);
}

public interface IRefreshablePage
{
    Task RefreshAsync();
}
