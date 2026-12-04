using LiveBot.Core.Repository.Models.Discord;
using LiveBot.Core.Repository.Models.Streams;

namespace LiveBot.Core.Tests;

public class BaseModelTests
{
    [Fact]
    public void Models_with_the_same_saved_id_are_equal()
    {
        var left = new StreamUser { Id = 42, Username = "left" };
        var right = new StreamUser { Id = 42, Username = "right" };

        Assert.True(left.Equals(right));
        Assert.True(left == right);
        Assert.False(left != right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    [Fact]
    public void Models_with_different_ids_are_not_equal()
    {
        var left = new StreamUser { Id = 1 };
        var right = new StreamUser { Id = 2 };

        Assert.False(left.Equals(right));
        Assert.True(left != right);
    }

    [Fact]
    public void Unsaved_models_are_equal_only_to_themselves()
    {
        var first = new StreamUser();
        var second = new StreamUser();

        Assert.True(first.Equals(first));
        Assert.False(first.Equals(second));
        Assert.False(first == second);
    }

    [Fact]
    public void Null_handling_in_equality_operators()
    {
        StreamUser? missing = null;
        var user = new StreamUser { Id = 1 };

        Assert.False(user == missing);
        Assert.False(missing == user);
        Assert.True(missing == null);
        Assert.False(user.Equals(null));
    }

    [Fact]
    public void Equals_object_rejects_a_different_model_type_with_the_same_id()
    {
        var user = new StreamUser { Id = 7 };
        var guild = new DiscordGuild { Id = 7 };

        Assert.False(user.Equals((object)guild));
    }

    [Fact]
    public void Saved_models_work_as_dictionary_keys_across_instances()
    {
        var lookup = new Dictionary<StreamUser, string> { [new StreamUser { Id = 5 }] = "found" };

        Assert.Equal("found", lookup[new StreamUser { Id = 5 }]);
    }

    [Fact]
    public void New_models_default_to_not_deleted_with_a_utc_timestamp()
    {
        var before = DateTime.UtcNow;
        var user = new StreamUser();

        Assert.False(user.Deleted);
        Assert.Equal(DateTimeKind.Utc, user.TimeStamp.Kind);
        Assert.InRange(user.TimeStamp, before, DateTime.UtcNow);
    }
}
