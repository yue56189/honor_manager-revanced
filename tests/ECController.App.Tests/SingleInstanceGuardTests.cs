using ECController.App;

namespace ECController.App.Tests;

public class SingleInstanceGuardTests
{
    [Fact]
    public void Dispose_on_non_first_instance_does_not_throw()
    {
        string name = "Global\\ECController.Tests." + Guid.NewGuid().ToString("N");

        using SingleInstanceGuard first = new(name);
        using SingleInstanceGuard second = new(name);

        second.Dispose();
    }
}
