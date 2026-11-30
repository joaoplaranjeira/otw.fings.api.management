# Integração frontend — sincronização de empréstimos e orçamentos sobrepostos

As rotas abaixo são relativas a `/api/households/{householdId}` e requerem `Authorization: Bearer <token>`.

## Sincronizar pagamentos de um empréstimo

`POST /loans/{loanId}/payments/sync`, sem corpo.

Disponibiliza a ação **Sincronizar pagamentos** no detalhe do empréstimo quando há uma despesa recorrente ligada e o utilizador tem permissões de escrita. A API importa despesas confirmadas já registadas para a regra atualmente ligada, desde `startDate` (inclusive) até ontem, pela data de Lisboa.

A API usa o valor de cada despesa, processa-as por ordem de data e calcula cada amortização sobre o saldo em dívida. A sincronização termina quando o capital fica liquidado. Os pagamentos existentes são preservados e uma despesa só pode originar um pagamento. Pagamentos manuais sem `expenseId` continuam a contar para o saldo e ficam sem associação automática.

Resposta `200 OK`

```json
{
  "createdCount": 1,
  "outstandingPrincipal": 1102.00,
  "status": "Active",
  "payments": [
    {
      "id": "f1b4ce0e-6749-44b5-a81b-e6aa6f3c04de",
      "expenseId": "186cf7a1-a002-46d2-898c-e8657df0e22e",
      "date": "2026-10-01",
      "amount": 110.00,
      "principalAmount": 98.00,
      "interestAmount": 12.00,
      "type": "RegularPayment",
      "description": "Pagamento automático — Prestação"
    }
  ]
}
```

`payments` contém os pagamentos criados nesse pedido. Quando não há nada a importar, a API devolve `200` com `createdCount: 0` e `payments: []`. Usa `createdCount` para informar o utilizador e atualiza o detalhe (`GET /loans/{loanId}`) e o plano (`GET /loans/{loanId}/payment-plan`).

- `403` se o utilizador não tiver permissões de escrita.
- `404` se o empréstimo não existir no agregado.
- `409` se não houver despesa recorrente ligada, se o empréstimo estiver cancelado ou se houver um conflito de gravação. Mostra o `detail` de `ProblemDetails` e permite repetir a sincronização em caso de conflito concorrente.

## Vários orçamentos no mesmo mês

Um agregado pode criar orçamentos com períodos iguais ou parcialmente sobrepostos. Remove a validação de sobreposição no formulário. Os campos e o formato de resposta de `POST /budgets` mantêm-se.

- `GET /budgets` devolve cada orçamento separadamente. Usa `id` como chave na lista.
- `GET /incomes?from=…&to=…` pode devolver várias receitas planeadas com a mesma data, uma por orçamento. Usa `id` como chave e `budgetPeriodId` para identificar o orçamento de origem.
- `GET /dashboard/{year}/{month}` mantém o formato existente. `budget` soma os valores mensais dos orçamentos ativos, `categories[].budget` soma as alocações da mesma categoria e `available` desconta as despesas confirmadas uma vez. Usa os totais devolvidos pela API. As análises e os alertas também usam o orçamento mensal agregado.

Por exemplo, dois orçamentos ativos de 1 500 € e 1 600 € dão um `budget` de 3 100 €. Se ambos alocarem verbas de 500 € e 300 € à mesma categoria, o orçamento dessa categoria no dashboard é de 800 €.
