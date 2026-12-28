using CertAdmin.Demo;
using CertSecurity.Core.Contracts;

namespace CertAdmin;

internal sealed partial class AdminDialog
{
    private Action PlanForm(Subscription? plan)
    {
        Title = plan == null ? "Nova licença de software" : "Editar licença";
        var product = Input("Produto", plan?.Product ?? "");
        var supplier = Input("Fornecedor", plan?.Supplier ?? "");
        var seats = Input("Quantidade de vagas", plan?.Capacity.ToString() ?? "");
        var end = Input("Vencimento (dd/mm/aaaa)", plan?.End.ToString("dd/MM/yyyy", br) ?? "");
        return () =>
        {
            if (!int.TryParse(seats.Text, out var capacity)) throw new FormatException("Informe um número inteiro de vagas.");
            data.SavePlan(plan?.Id, product.Text ?? "", supplier.Text ?? "", capacity, ReadDate(end));
        };
    }
    private Action SeatForm(Subscription plan, bool assign)
    {
        Title = assign ? "Atribuir licença" : "Liberar vaga";
        Note($"{plan.Product} · {plan.Supplier}");
        var assigned = data.Assigned(plan.Id);
        var users = assign ? data.People.Where(p => p.Active && !assigned.Contains(p)).ToArray() : assigned;
        var choice = Choices<Person>("Usuário", users, null);
        if (users.Length == 0) Note("Nenhum usuário disponível para esta operação.");
        save.Content = assign ? "Atribuir" : "Liberar";
        return () =>
        {
            if (choice.SelectedItem is not Person person) throw new InvalidOperationException("Selecione um usuário.");
            data.SetSeat(plan.Id, person.Id, assign);
        };
    }
    private Action RemovePlan(Subscription plan)
    {
        Title = "Excluir licença";
        Note($"{plan.Product} · {plan.Supplier}");
        Note("A exclusão exige que todas as vagas estejam livres.");
        save.Content = "Excluir";
        save.IsDefault = false;
        return () => data.DeletePlan(plan.Id);
    }
}
