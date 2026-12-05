using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.MyProfile.Commands.RemoveMyAvatar;
using Application.MyProfile.Commands.UploadMyAvatar;
using Application.MyProfile.Dtos.Response;
using Application.MyProfile.Queries.GetMyProfile;
using NSubstitute;
using Xunit;

namespace Tests;

public class MyProfileHandlersTests
{
    private readonly IProfileService _profiles = Substitute.For<IProfileService>();
    private readonly IAuthenticatedUserAccessor _accessor = Substitute.For<IAuthenticatedUserAccessor>();
    private readonly IFileStorageService _files = Substitute.For<IFileStorageService>();

    public MyProfileHandlersTests() => _accessor.ResolveUserIdAsync(Arg.Any<CancellationToken>()).Returns(42);

    [Fact]
    public async Task The_profile_is_read_for_the_signed_in_user_and_is_empty_when_there_is_none()
    {
        var dto = new ProfileDto { Id = 42, FullName = "Ali Aliyev" };
        _profiles.GetAsync(42, Arg.Any<CancellationToken>()).Returns(dto);
        var h = new GetMyProfileQueryHandler(_profiles, _accessor);

        Assert.Same(dto, await h.Handle(new GetMyProfileQuery(), default));

        _accessor.ResolveUserIdAsync(Arg.Any<CancellationToken>()).Returns(7);
        Assert.Null(await h.Handle(new GetMyProfileQuery(), default));
    }

    [Fact]
    public async Task A_new_avatar_is_stored_under_an_avatar_name_and_attached_to_the_signed_in_user()
    {
        using var content = new MemoryStream(new byte[] { 1, 2 });
        _files.UploadAsync(content, "avatar.png", "image/png", Arg.Any<CancellationToken>()).Returns("/uploads/a.png");
        _profiles.SetAvatarAsync(42, "/uploads/a.png", Arg.Any<CancellationToken>()).Returns(true);

        var url = await new UploadMyAvatarCommandHandler(_profiles, _accessor, _files).Handle(new UploadMyAvatarCommand(content, ".png", "image/png"), default);

        Assert.Equal("/uploads/a.png", url);
    }

    [Fact]
    public async Task When_the_user_cannot_be_updated_no_address_is_returned()
    {
        using var content = new MemoryStream();
        _files.UploadAsync(default!, default!, default!, default).ReturnsForAnyArgs("/uploads/a.png");
        _profiles.SetAvatarAsync(42, "/uploads/a.png", Arg.Any<CancellationToken>()).Returns(false);

        var url = await new UploadMyAvatarCommandHandler(_profiles, _accessor, _files).Handle(new UploadMyAvatarCommand(content, ".png", "image/png"), default);

        Assert.Null(url);
    }

    [Fact]
    public async Task Removing_the_avatar_clears_it_for_the_signed_in_user_and_reports_whether_it_worked()
    {
        _profiles.SetAvatarAsync(42, null, Arg.Any<CancellationToken>()).Returns(true);
        var h = new RemoveMyAvatarCommandHandler(_profiles, _accessor);

        Assert.True(await h.Handle(new RemoveMyAvatarCommand(), default));

        _profiles.SetAvatarAsync(42, null, Arg.Any<CancellationToken>()).Returns(false);
        Assert.False(await h.Handle(new RemoveMyAvatarCommand(), default));
        await _files.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, default);
    }
}
