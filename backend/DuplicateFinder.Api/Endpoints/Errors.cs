namespace DuplicateFinder.Api;

public static class Errors
{
    public static IResult Problem(int status, string code, string title) =>
        Results.Problem(statusCode: status, title: title,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    public static IResult InvalidUpload() => Problem(400, "invalid_upload", "Choose one valid file.");
    public static IResult TooLarge() => Problem(413, "upload_limit", "Upload limit exceeded.");
    public static IResult Unavailable() => Problem(503, "unavailable", "A required resource is unavailable.");
}
