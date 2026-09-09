namespace TBS.EndToEnd.Tests.Fakes;

/// <summary>
/// Locates the checked-in feed fixture files, which the csproj copies next to
/// the test assembly.
/// </summary>
internal static class FeedFixtures
{
    public const string GoogleShoppingPage1 = "google-shopping-page-1.xml";
    public const string GoogleShoppingPage2Empty = "google-shopping-page-2-empty.xml";

    public static string ReadAllText(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName);

        if (!File.Exists(path))
            throw new FileNotFoundException(
                $"Feed fixture '{fileName}' was not copied to the output directory. " +
                "Check the <None Include=\"Fixtures\\*.xml\"> item in TBS.EndToEnd.Tests.csproj.",
                path);

        return File.ReadAllText(path);
    }
}
