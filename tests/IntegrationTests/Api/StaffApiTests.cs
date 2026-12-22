using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace IntegrationTests.Api;

[Collection("api")]
public class StaffApiTests(ApiFixture api)
{
    private static Task<HttpResponseMessage> Add(Merchant owner, string email, string role) =>
        owner.Http.PostAsJsonAsync("/api/v1/merchant/staff", new { email, role });

    private static async Task<Guid> MembershipOf(Merchant owner, string email) =>
        (await (await owner.Http.GetAsync("/api/v1/merchant/staff")).Json()).EnumerateArray()
            .First(x => x.GetProperty("email").GetString()!.Equals(email, StringComparison.OrdinalIgnoreCase)).GetProperty("tenantMembershipId").GetGuid();

    [Fact]
    public async Task An_owner_adds_an_existing_user_and_the_role_decides_what_they_can_do()
    {
        var owner = await api.NewMerchantAsync();
        var agent = await api.NewUserAsync();
        Assert.Equal(HttpStatusCode.Created, (await Add(owner, agent.Email, "support_agent")).StatusCode);

        var team = (await (await owner.Http.GetAsync("/api/v1/merchant/staff")).Json()).EnumerateArray().ToList();
        Assert.Equal(2, team.Count);
        Assert.Single(team, x => x.GetProperty("isYou").GetBoolean());

        var http = api.ClientFor(agent, owner.TenantId);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/merchant/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsJsonAsync("/api/v1/merchant/products", new { name = "X", slug = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/v1/merchant/staff")).StatusCode); // only owners manage the team
        // The new member sees the store in their own list.
        Assert.Contains((await (await api.ClientFor(agent).GetAsync("/api/v1/me/tenants")).Json()).EnumerateArray(),
            t => t.GetProperty("tenantId").GetGuid() == owner.TenantId);
    }

    [Fact]
    public async Task Adding_validates_the_input_and_refuses_unknown_accounts_and_duplicates()
    {
        var owner = await api.NewMerchantAsync();
        var person = await api.NewUserAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await Add(owner, person.Email, "emperor")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Add(owner, "", "marketing")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Add(owner, $"nobody-{Guid.NewGuid():N}@example.com", "marketing")).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await Add(owner, person.Email.ToUpperInvariant(), "marketing")).StatusCode); // email case does not matter
        Assert.Equal(HttpStatusCode.Conflict, (await Add(owner, person.Email, "marketing")).StatusCode);
    }

    [Fact]
    public async Task Role_changes_suspension_and_removal_take_effect_on_the_next_request()
    {
        var owner = await api.NewMerchantAsync();
        var staff = await api.NewUserAsync();
        await Add(owner, staff.Email, "marketing");
        var id = await MembershipOf(owner, staff.Email);
        var http = api.ClientFor(staff, owner.TenantId);
        var newProduct = new { name = "Tee", slug = "tee" };

        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsJsonAsync("/api/v1/merchant/products", newProduct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.PutAsJsonAsync($"/api/v1/merchant/staff/{id}", new { role = "store_manager" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await http.PostAsJsonAsync("/api/v1/merchant/products", newProduct)).StatusCode); // same token, new role

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.PutAsJsonAsync($"/api/v1/merchant/staff/{id}", new { status = "Suspended" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/v1/merchant/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.PutAsJsonAsync($"/api/v1/merchant/staff/{id}", new { status = "Active" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/merchant/me")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.DeleteAsync($"/api/v1/merchant/staff/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/v1/merchant/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Add(owner, staff.Email, "support_agent")).StatusCode); // can be added again
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/merchant/orders")).StatusCode);
    }

    [Fact]
    public async Task Nobody_can_change_their_own_access_and_a_second_owner_can_be_demoted_by_the_first()
    {
        var owner = await api.NewMerchantAsync();
        var me = (await (await owner.Http.GetAsync("/api/v1/merchant/staff")).Json()).EnumerateArray().Single();
        var myId = me.GetProperty("tenantMembershipId").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.Http.PutAsJsonAsync($"/api/v1/merchant/staff/{myId}", new { role = "marketing" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.Http.DeleteAsync($"/api/v1/merchant/staff/{myId}")).StatusCode);

        var partner = await api.NewUserAsync();
        await Add(owner, partner.Email, "owner");
        var partnerId = await MembershipOf(owner, partner.Email);
        Assert.Equal(HttpStatusCode.OK, (await api.ClientFor(partner, owner.TenantId).GetAsync("/api/v1/merchant/staff")).StatusCode); // owners manage the team
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.PutAsJsonAsync($"/api/v1/merchant/staff/{partnerId}", new { role = "marketing" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(partner, owner.TenantId).GetAsync("/api/v1/merchant/staff")).StatusCode);
    }

    [Fact]
    public async Task One_stores_team_cannot_touch_another_stores_team()
    {
        var a = await api.NewMerchantAsync();
        var b = await api.NewMerchantAsync();
        var staff = await api.NewUserAsync();
        await Add(a, staff.Email, "marketing");
        var id = await MembershipOf(a, staff.Email);

        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.PutAsJsonAsync($"/api/v1/merchant/staff/{id}", new { role = "owner" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.DeleteAsync($"/api/v1/merchant/staff/{id}")).StatusCode);
        Assert.Single((await (await b.Http.GetAsync("/api/v1/merchant/staff")).Json()).EnumerateArray()); // only B's own owner
        Assert.Empty((await (await b.Http.GetAsync("/api/v1/merchant/audit")).Json()).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Team_changes_are_written_to_the_audit_log_with_who_did_them()
    {
        var owner = await api.NewMerchantAsync();
        var staff = await api.NewUserAsync();
        await Add(owner, staff.Email, "marketing");
        var id = await MembershipOf(owner, staff.Email);
        await owner.Http.PutAsJsonAsync($"/api/v1/merchant/staff/{id}", new { role = "support_agent" });
        await owner.Http.PutAsJsonAsync($"/api/v1/merchant/staff/{id}", new { status = "Suspended" });
        await owner.Http.DeleteAsync($"/api/v1/merchant/staff/{id}");

        var items = (await (await owner.Http.GetAsync("/api/v1/merchant/audit")).Json()).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(new[] { "staff.added", "staff.removed", "staff.role_changed", "staff.suspended" }, items.Select(x => x.GetProperty("action").GetString()!).Order().ToArray());
        Assert.All(items, x => Assert.Equal(owner.User.Email, x.GetProperty("actorEmail").GetString()));
        var changed = items.Single(x => x.GetProperty("action").GetString() == "staff.role_changed");
        Assert.Contains("marketing to support_agent", changed.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task The_roles_endpoint_describes_what_each_role_can_do()
    {
        var owner = await api.NewMerchantAsync();
        var roles = (await (await owner.Http.GetAsync("/api/v1/merchant/roles")).Json()).EnumerateArray()
            .ToDictionary(x => x.GetProperty("role").GetString()!, x => x.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()).ToList());
        Assert.Contains("staff.invite", roles["owner"]);
        Assert.DoesNotContain("staff.invite", roles["store_manager"]);
        Assert.Contains("orders.manage", roles["support_agent"]);
        Assert.DoesNotContain("catalog.write", roles["marketing"]);
    }
}
