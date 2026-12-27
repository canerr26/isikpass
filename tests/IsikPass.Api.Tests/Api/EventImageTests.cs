using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace IsikPass.Api.Tests.Api;

public class EventImageTests : ApiTest
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8];
    private static readonly byte[] Webp = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, 1, 2];

    private static Task<HttpResponseMessage> Upload(HttpClient client, int eventId, byte[] content, string name = "photo.jpg")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return client.PutAsync($"/api/manage/events/{eventId}/image", new MultipartFormDataContent { { file, "image", name } });
    }

    [Fact]
    public async Task Manager_uploads_a_photo_that_students_see_on_the_event()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var saved = await (await Upload(manager, World.FreeEvent, Jpeg)).Json();
        var url = saved.Str("imageUrl");

        var student = await App.LoginAs(TestData.Student);
        var ev = await (await student.GetAsync($"/api/events/{World.FreeEvent}")).Json();
        Assert.Equal(url, ev.Str("imageUrl"));
        var listed = (await (await student.GetAsync("/api/events")).Json()).GetProperty("items").EnumerateArray()
            .Single(e => e.Int("eventId") == World.FreeEvent);
        Assert.Equal(url, listed.Str("imageUrl"));

        var image = await student.GetAsync(url);
        await image.Status(HttpStatusCode.OK);
        Assert.Equal("image/jpeg", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Jpeg, await image.Content.ReadAsByteArrayAsync());
        Assert.Contains("immutable", image.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task A_new_photo_replaces_the_old_file_and_url()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var first = (await (await Upload(manager, World.FreeEvent, Jpeg)).Json()).Str("imageUrl");
        var second = (await (await Upload(manager, World.FreeEvent, Webp, "photo.webp")).Json()).Str("imageUrl");

        Assert.NotEqual(first, second);
        Assert.Equal("image/webp", (await manager.GetAsync(second)).Content.Headers.ContentType?.MediaType);
        Assert.Single(Directory.GetFiles(App.ImageFolder));
    }

    [Fact]
    public async Task Only_real_images_of_at_most_5_mb_are_accepted()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray();
        var big = new byte[5 * 1024 * 1024 + 1];
        Jpeg.CopyTo(big, 0);

        foreach (var content in new[] { svg, big, "%PDF-1.4"u8.ToArray() })
        {
            var problem = await (await Upload(manager, World.FreeEvent, content, "photo.jpg")).Json(HttpStatusCode.BadRequest);
            Assert.Equal(["image"], problem.FieldErrors());
        }
        Assert.False(Directory.Exists(App.ImageFolder) && Directory.EnumerateFiles(App.ImageFolder).Any());
    }

    [Fact]
    public async Task Photos_of_other_clubs_and_hidden_drafts_are_out_of_reach()
    {
        var manager = await App.LoginAs(TestData.Manager);
        await (await Upload(manager, World.DraftEvent, Jpeg)).Status(HttpStatusCode.OK);
        await (await Upload(manager, World.RoboticsEvent, Jpeg)).Status(HttpStatusCode.NotFound);

        var student = await App.LoginAs(TestData.Student);
        await (await student.GetAsync($"/api/events/{World.DraftEvent}/image")).Status(HttpStatusCode.NotFound);
        await (await Upload(student, World.FreeEvent, Jpeg)).Status(HttpStatusCode.Forbidden);
        await (await student.GetAsync($"/api/events/{World.FreeEvent}/image")).Status(HttpStatusCode.NotFound); // no photo yet
    }

    [Fact]
    public async Task Manager_removes_the_photo()
    {
        var manager = await App.LoginAs(TestData.Manager);
        await Upload(manager, World.FreeEvent, Jpeg);

        await (await manager.DeleteAsync($"/api/manage/events/{World.FreeEvent}/image")).Status(HttpStatusCode.NoContent);
        Assert.True((await (await manager.GetAsync($"/api/events/{World.FreeEvent}")).Json()).IsNull("imageUrl"));
        Assert.Empty(Directory.GetFiles(App.ImageFolder));
    }
}
