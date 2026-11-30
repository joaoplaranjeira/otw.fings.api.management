# Integração frontend — contas poupança e empréstimos

Todos os endpoints requerem `Authorization: Bearer <token>` e estão limitados a um agregado ao qual o utilizador pertence. Um utilizador com papel `Viewer` pode consultar, mas não pode criar ou alterar dados. Os enums são enviados e recebidos como strings.

## Contas poupança

Base URL: `/api/households/{householdId}/savings-accounts`

### Listar contas

`GET /api/households/{householdId}/savings-accounts?includeInactive=false`

Cada conta inclui o saldo e os totais calculados a partir dos movimentos, bem como a lista de movimentos por ordem decrescente de data.

```json
[
  {
    "id": "uuid",
    "name": "Fundo de emergência",
    "institution": "Banco",
    "description": "Reserva familiar",
    "balance": 1105.00,
    "totalDeposits": 1200.00,
    "totalInterest": 5.00,
    "totalWithdrawals": 100.00,
    "isActive": true,
    "transactions": []
  }
]
```

Para obter apenas uma conta: `GET /api/households/{householdId}/savings-accounts/{accountId}`.

### Criar uma conta

`POST /api/households/{householdId}/savings-accounts`

```json
{
  "name": "Fundo de emergência",
  "institution": "Banco",
  "description": "Reserva familiar",
  "initialBalance": 1000.00,
  "initialBalanceDate": "2026-01-01"
}
```

`initialBalance` é opcional e não pode ser negativo. Quando é superior a zero, a API cria um movimento `InitialDeposit`. `initialBalanceDate` é opcional; na sua ausência é usada a data atual.

### Alterar ou arquivar uma conta

`PATCH /api/households/{householdId}/savings-accounts/{accountId}`

```json
{
  "name": "Fundo de emergência",
  "institution": "Banco",
  "description": "Reserva familiar",
  "isActive": false
}
```

Uma conta inativa continua disponível com `includeInactive=true`, mas deixa de aceitar movimentos.

### Registar um movimento

`POST /api/households/{householdId}/savings-accounts/{accountId}/transactions`

```json
{
  "date": "2026-02-01",
  "amount": 200.00,
  "type": "Deposit",
  "description": "Reforço mensal"
}
```

Tipos aceites:

- `Deposit`: reforço da poupança;
- `Interest`: juros creditados;
- `Withdrawal`: levantamento;
- `Fee`: comissão ou encargo.

`InitialDeposit` é reservado à criação da conta. Todos os valores são positivos; o tipo define se o movimento soma ou subtrai ao saldo. Levantamentos e comissões que deixariam o saldo negativo são rejeitados com HTTP `400`.

Resposta `201`:

```json
{
  "id": "uuid",
  "date": "2026-02-01",
  "amount": 200.00,
  "balanceChange": 200.00,
  "type": "Deposit",
  "description": "Reforço mensal"
}
```

## Empréstimos

Base URL: `/api/households/{householdId}/loans`

### Criar um empréstimo

`POST /api/households/{householdId}/loans`

```json
{
  "name": "Crédito automóvel",
  "lender": "Banco",
  "originalPrincipal": 15000.00,
  "annualInterestRate": 6.5,
  "termMonths": 60,
  "startDate": "2026-12-01",
  "recurringExpenseId": "uuid-ou-null"
}
```

`annualInterestRate` é uma percentagem anual (por exemplo, `6.5` significa 6,5%). O prazo é indicado em meses. `recurringExpenseId` é opcional e tem de identificar uma despesa recorrente do mesmo agregado que ainda não esteja ligada a outro empréstimo.

### Listar e consultar

- `GET /api/households/{householdId}/loans?includeClosed=false`
- `GET /api/households/{householdId}/loans/{loanId}`

```json
{
  "id": "uuid",
  "name": "Crédito automóvel",
  "lender": "Banco",
  "originalPrincipal": 15000.00,
  "annualInterestRate": 6.5,
  "termMonths": 60,
  "startDate": "2026-12-01",
  "outstandingPrincipal": 14750.00,
  "totalPrincipalPaid": 250.00,
  "totalInterestPaid": 81.25,
  "status": "Active",
  "recurringExpenseId": "uuid-ou-null",
  "payments": []
}
```

Estados: `Active`, `Paid` e `Cancelled`. Ao liquidar todo o capital, a API altera automaticamente o estado para `Paid`.

Para mostrar os totais da conta corrente, usa `totalPrincipalPaid` para o montante amortizado sem juros e `totalInterestPaid` para os juros registados nos pagamentos. As respostas de empréstimos incluem também `totalAccruedInterest` para a estimativa dos juros acumulados até à data de Lisboa e `outstandingInterest` para a parte estimada ainda por pagar.

A estimativa considera os vencimentos mensais do prazo contratual, começando em `startDate`. Em cada vencimento, aplica a taxa anual dividida por 12 ao capital em dívida antes dos movimentos desse dia. Deduz os juros pagos até à data da consulta para apurar a parte em aberto, sem capitalização ou juros de mora. Os campos existentes continuam a refletir todos os pagamentos registados, incluindo os que tenham data futura. O cálculo serve para consulta e não altera a repartição das prestações registadas nem o estado do empréstimo.

### Alterar dados e ligar uma despesa recorrente

`PATCH /api/households/{householdId}/loans/{loanId}`

```json
{
  "name": "Crédito automóvel",
  "lender": "Banco",
  "recurringExpenseId": "uuid-ou-null",
  "status": "Active"
}
```

Enviar `null` em `recurringExpenseId` remove a ligação. Um empréstimo só pode ser marcado como `Paid` quando o capital em dívida for zero.

### Registar pagamento ou amortização

`POST /api/households/{householdId}/loans/{loanId}/payments`

Pagamento normal:

```json
{
  "date": "2027-01-01",
  "amount": 331.25,
  "type": "RegularPayment",
  "description": "Prestação de janeiro"
}
```

Amortização extraordinária:

```json
{
  "date": "2027-01-15",
  "amount": 1000.00,
  "type": "ExtraAmortization",
  "description": "Amortização antecipada"
}
```

Num `RegularPayment`, a API calcula primeiro o juro mensal sobre o capital em dívida (`taxa anual / 12`) e aplica o restante ao capital. `ExtraAmortization` e `Adjustment` são aplicados diretamente ao capital.

```json
{
  "id": "uuid",
  "expenseId": null,
  "date": "2027-01-01",
  "amount": 331.25,
  "principalAmount": 250.00,
  "interestAmount": 81.25,
  "type": "RegularPayment",
  "description": "Prestação de janeiro"
}
```

### Gerar o plano de pagamentos

`GET /api/households/{householdId}/loans/{loanId}/payment-plan`

O plano é recalculado no momento do pedido a partir do capital ainda em dívida, da taxa anual e do número de prestações regulares que faltam. Assim, uma amortização extraordinária reduz os pagamentos projetados seguintes. É usado o método de prestação constante (sistema francês), com arredondamento monetário a duas casas decimais.

```json
{
  "loanId": "uuid",
  "generatedAt": "2026-11-30",
  "outstandingPrincipal": 15000.00,
  "estimatedMonthlyPayment": 293.49,
  "remainingPayments": 60,
  "totalProjectedInterest": 2609.40,
  "items": [
    {
      "number": 1,
      "dueDate": "2026-12-01",
      "openingPrincipal": 15000.00,
      "payment": 293.49,
      "principal": 212.24,
      "interest": 81.25,
      "closingPrincipal": 14787.76
    }
  ]
}
```

### Comportamento da despesa recorrente ligada

Quando a materialização cria uma despesa a partir da despesa recorrente ligada:

1. é criada a despesa mensal normal;
2. é criado, na mesma transação, um `LoanPayment` do tipo `RegularPayment`;
3. `expenseId` no pagamento permite navegar para a despesa que lhe deu origem;
4. a restrição única sobre `expenseId` e a idempotência da materialização impedem a amortização duplicada;
5. o empréstimo passa automaticamente a `Paid` quando o capital chega a zero.

As novas materializações geram pagamentos a partir da data de início do empréstimo. Para importar despesas já materializadas, usa a sincronização abaixo.

### Sincronizar pagamentos históricos

`POST /api/households/{householdId}/loans/{loanId}/payments/sync`

O pedido é enviado sem corpo. A API usa as despesas confirmadas da regra atualmente ligada, desde `startDate` (inclusive) até ontem, segundo a data de Lisboa. Usa o valor registado em cada despesa, por ordem de data, e termina se o capital ficar liquidado.

A resposta `200` inclui `createdCount`, `outstandingPrincipal`, `status` e `payments`, com os pagamentos criados neste pedido. Se não houver despesas elegíveis por importar, retorna `createdCount: 0` e `payments: []`. Cada despesa só pode originar um pagamento. A API conserva os pagamentos já registados e calcula as novas amortizações sobre o saldo atual. Pagamentos manuais sem `expenseId` continuam a contar para o saldo e não são associados automaticamente a uma despesa.

Depois da sincronização, atualiza o detalhe e o plano de pagamentos. A API devolve `409` se não houver uma regra ligada, se o empréstimo estiver cancelado ou se uma alteração concorrente impedir a gravação. Neste último caso, a UI pode repetir o pedido.

## Erros relevantes para a UI

A API usa `ProblemDetails`:

- `400`: dados inválidos, saldo insuficiente ou pagamento que não amortiza capital;
- `403`: utilizador fora do agregado ou `Viewer` a tentar escrever;
- `404`: conta poupança ou empréstimo inexistente;
- `409`: conta/empréstimo inativo, empréstimo já liquidado ou despesa recorrente já ligada.

Depois de criar ou alterar um movimento, a UI deve voltar a obter a conta ou o empréstimo para apresentar os totais e o plano recalculados.
