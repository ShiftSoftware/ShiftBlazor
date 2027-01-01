using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using ShiftSoftware.ShiftIdentity.Blazor;
using ShiftSoftware.ShiftIdentity.Blazor.Extensions;
using ShiftSoftware.ShiftIdentity.Core.DTOs;
using ShiftSoftware.ShiftIdentity.Core.Enums;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.UserAvatar;

public class UserAvatarTests : ShiftBlazorTestContext
{
    [Fact]
    public void ShowsTheUserWhenTheSessionComesBackAfterTheFirstRead()
    {
        var storage = new Storage();
        Services.AddSingleton<IIdentityTokenStorage>(storage);
        Services.AddShiftIdentity("app", "http://localhost/api/", "http://localhost");
        var auth = this.AddAuthorization();
        Render<IncludeMudProviders>();

        var avatar = Render<ShiftSoftware.ShiftBlazor.Components.UserAvatar>();
        Assert.DoesNotContain("Jane Doe", avatar.Markup);

        // A token with a step in progress is returned as it is saved, so this test needs no Login JS.
        storage.Token = new() { Flow = AuthPurpose.ChangePassword, UserData = new() { FullName = "Jane Doe" } };
        auth.SetAuthorized("jane");

        avatar.WaitForAssertion(() => Assert.Contains("Jane Doe", avatar.Markup));
    }

    private sealed class Storage : IIdentityTokenStorage
    {
        public TokenDTO? Token { get; set; }
        public TokenDTO? Read() => Token;
        public Task<TokenDTO?> ReadAsync() => Task.FromResult(Token);
        public Task WriteAsync(TokenDTO token) { Token = token; return Task.CompletedTask; }
        public Task RemoveAsync() { Token = null; return Task.CompletedTask; }
    }
}
