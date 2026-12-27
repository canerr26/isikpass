using Microsoft.AspNetCore.Http.HttpResults;

namespace IsikPass.Api.Web;

public static class EndpointResults
{
    // Runs a command and answers 204 No Content, so command endpoints stay one line.
    public static async Task<NoContent> ThenNoContent(this Task command)
    {
        await command;
        return TypedResults.NoContent();
    }
}
