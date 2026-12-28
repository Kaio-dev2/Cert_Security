namespace CertAdmin.Demo;

// A named seat is an assignment, never an activation key.
public record Subscription(int Id, string Product, string Supplier, int Capacity, DateOnly End);

public sealed partial class AccessDirectory
{
    private readonly List<Subscription> subscriptions = [];
    private readonly HashSet<(int Plan, int Person)> seats = [];
    public IReadOnlyList<Subscription> Subscriptions => subscriptions.AsReadOnly();
    public Person[] Assigned(int plan) => people.Where(p => seats.Contains((plan, p.Id))).ToArray();
    public Subscription[] PlansFor(int person) => subscriptions.Where(s => seats.Contains((s.Id, person))).ToArray();

    public Subscription SavePlan(int? id, string product, string supplier, int capacity, DateOnly end)
    {
        product = Field(product);
        supplier = Field(supplier);
        Check(capacity > 0, "Informe uma quantidade positiva de vagas.");
        Check(!subscriptions.Any(s => s.Id != id && s.Product.Equals(product, StringComparison.OrdinalIgnoreCase)
            && s.Supplier.Equals(supplier, StringComparison.OrdinalIgnoreCase)), "Produto e fornecedor já cadastrados.");
        var old = id.HasValue ? subscriptions.Single(s => s.Id == id) : null;
        if (old != null && Assigned(old.Id).Length > 0)
        {
            Check(capacity >= Assigned(old.Id).Length, "Libere vagas antes de reduzir o limite.");
            Check(old.Product == product && old.Supplier == supplier, "Libere os vínculos antes de mudar o produto ou fornecedor.");
        }
        var plan = new Subscription(id ?? next++, product, supplier, capacity, end);
        if (old == null) subscriptions.Add(plan);
        else subscriptions[subscriptions.IndexOf(old)] = plan;
        Log(old == null ? "Licença cadastrada" : "Licença editada", $"{product} · {capacity} vagas · até {end:dd/MM/yyyy}");
        return plan;
    }

    public void SetSeat(int planId, int personId, bool assign)
    {
        var plan = subscriptions.Single(s => s.Id == planId);
        var user = User(personId);
        if (assign)
        {
            Check(user.Active && plan.End >= Today, "Conta bloqueada ou licença vencida.");
            Check(Assigned(planId).Length < plan.Capacity, "Não há vagas disponíveis.");
            Check(seats.Add((planId, personId)), "Usuário já vinculado.");
        }
        else Check(seats.Remove((planId, personId)), "Usuário sem vínculo com esta licença.");
        Log(assign ? "Licença atribuída" : "Vaga liberada", $"{plan.Product} · {user.Email}");
    }

    public void DeletePlan(int id)
    {
        var plan = subscriptions.Single(s => s.Id == id);
        Check(Assigned(id).Length == 0, "Libere as vagas antes de excluir a licença.");
        subscriptions.Remove(plan);
        Log("Licença excluída", plan.Product);
    }
}
