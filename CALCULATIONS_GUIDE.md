# Complete Calculations Guide - Every File Explained

This guide explains **ALL calculations** in every file of the application. Learn step-by-step how each calculation works.

---

## 📁 **Data/LedgerDataAccess.cs**

This is the **core calculation engine** for all financial operations.

### 1. **GetLedgerEntriesByPartyId()** - Running Balance Calculation

**Purpose:** Calculate running balance for each transaction in chronological order.

**Key Calculations:**

```csharp
decimal runningBalance = 0;  // Start with zero balance

// For each transaction:
if (transactionType == "Debit")
{
    debit = amount;
    runningBalance += amount;  // ADD debit to balance
}
else if (transactionType == "Credit")
{
    credit = amount;
    runningBalance -= amount;  // SUBTRACT credit from balance
}

// Store the running balance for this transaction
Balance = runningBalance;
```

**Example:**
- Transaction 1: Debit PKR 50,000 → Balance = 0 + 50,000 = **PKR 50,000**
- Transaction 2: Credit PKR 20,000 → Balance = 50,000 - 20,000 = **PKR 30,000**
- Transaction 3: Debit PKR 10,000 → Balance = 30,000 + 10,000 = **PKR 40,000**

**Formula:** `Balance = Previous Balance + Debit - Credit`

---

### 2. **GetLedgerSummary()** - Summary Calculations

**Purpose:** Calculate summary statistics from all ledger entries.

**Key Calculations:**

```csharp
// 1. Get the final running balance (last entry's balance)
decimal runningBalance = entries.Count > 0 ? entries.Last().Balance : 0;

// 2. Outstanding Amount = Only if balance is negative (customer owes money)
decimal outstandingAmount = runningBalance < 0 ? Math.Abs(runningBalance) : 0;
// Math.Abs() converts -40,000 to 40,000

// 3. Total Credit = Sum of ALL credit transactions
decimal totalCredit = entries.Sum(e => e.Credit);
// LINQ Sum() adds all Credit values together

// 4. Total Debit = Sum of ALL debit transactions
decimal totalDebit = entries.Sum(e => e.Debit);
```

**Formulas:**
- `RunningBalance = Last Entry's Balance`
- `OutstandingAmount = |RunningBalance| if RunningBalance < 0, else 0`
- `TotalCredit = Σ(Credit) for all entries`
- `TotalDebit = Σ(Debit) for all entries`

---

### 3. **GetReceivablesAgingReport()** - Aging Analysis

**Purpose:** Categorize outstanding receivables by how old they are.

**Key Calculations:**

```csharp
decimal runningBalance = 0;  // Start fresh for each customer

foreach (var trans in data.Transactions)
{
    // Step 1: Update running balance
    if (trans.Type == "Debit")
    {
        runningBalance += trans.Amount;  // Add debit
    }
    else if (trans.Type == "Credit")
    {
        runningBalance -= trans.Amount;  // Subtract credit
    }
    
    // Step 2: Categorize outstanding amounts by age
    if (trans.Type == "Debit" && runningBalance > 0)
    {
        // Only count if there's still outstanding amount
        decimal outstandingAmount = Math.Min(trans.Amount, runningBalance);
        // Math.Min() handles partial payments
        
        // Categorize by days aged
        if (trans.DaysAged <= 30)
            data.Current += outstandingAmount;
        else if (trans.DaysAged <= 60)
            data.Days31to60 += outstandingAmount;
        else if (trans.DaysAged <= 90)
            data.Days61to90 += outstandingAmount;
        else
            data.Over90 += outstandingAmount;
    }
}

// Final outstanding = current running balance
data.TotalOutstanding = runningBalance;
```

**Example:**
- Debit PKR 50,000 (45 days old) → Days31to60 = 50,000
- Credit PKR 20,000 → runningBalance = 30,000
- Debit PKR 30,000 (15 days old) → Current = 30,000
- **Total Outstanding = 60,000**

**Formulas:**
- `OutstandingAmount = Min(TransactionAmount, RunningBalance)`
- `TotalOutstanding = Final RunningBalance`

---

### 4. **GetOpeningBalance()** - SQL-Based Calculation

**Purpose:** Calculate balance before a specific date (for statements).

**SQL Calculation:**

```sql
SELECT 
    SUM(CASE WHEN [Type] = 'Debit' THEN [Amount] ELSE 0 END) - 
    SUM(CASE WHEN [Type] = 'Credit' THEN [Amount] ELSE 0 END) as OpeningBalance
FROM [dbo].[Transactions]
WHERE [PartyId] = @PartyId
  AND [Date] < @FromDate
```

**How it works:**
1. **SUM all Debits** before the date
2. **SUM all Credits** before the date
3. **Subtract Credits from Debits**

**Formula:** `OpeningBalance = Σ(Debits) - Σ(Credits) before date`

**Example:**
- Debits before date: 100,000 + 50,000 = 150,000
- Credits before date: 30,000 + 20,000 = 50,000
- **Opening Balance = 150,000 - 50,000 = 100,000**

---

## 📁 **Pages/CustomerStatementsPage.xaml.cs**

### **GenerateStatement()** - Statement Balance Calculation

**Purpose:** Generate account statement with running balance.

**Key Calculations:**

```csharp
// Step 1: Get opening balance (from SQL)
decimal openingBalance = LedgerDataAccess.GetOpeningBalance(customer.PartyId, fromDate);

// Step 2: Start running balance from opening balance
decimal runningBalance = openingBalance;

// Step 3: Process each transaction in the period
foreach (var t in dbTransactions.OrderBy(tr => tr.TransactionDate))
{
    // Update running balance: Add Debit, Subtract Credit
    runningBalance += t.Debit - t.Credit;
    
    // Store balance for this transaction
    Balance = runningBalance;
}

// Step 4: Calculate closing balance
decimal closingBalance = _statementTransactions.Count > 0 
    ? _statementTransactions.Last().Balance  // Last transaction's balance
    : openingBalance;  // If no transactions, use opening balance

// Step 5: Calculate outstanding (only if positive)
txtOutstanding.Text = closingBalance > 0 ? closingBalance : 0;
```

**Formula:** `RunningBalance = OpeningBalance + Σ(Debit - Credit) for period`

**Example:**
- Opening Balance: PKR 10,000
- Transaction 1: Debit 5,000 → Balance = 10,000 + 5,000 = **15,000**
- Transaction 2: Credit 8,000 → Balance = 15,000 - 8,000 = **7,000**
- Transaction 3: Debit 3,000 → Balance = 7,000 + 3,000 = **10,000**
- **Closing Balance = 10,000**

---

## 📁 **Pages/Page48Page.xaml.cs**

### **CalculateInstallmentAmount()** - Payment Plan Calculation

**Purpose:** Automatically calculate installment amount when user enters total amount, down payment, and number of installments.

**Key Calculation:**

```csharp
// Step 1: Parse user inputs
decimal totalAmount = decimal.Parse(txtTotalAmount.Text);
decimal downPayment = decimal.Parse(txtDownPayment.Text);
int installments = int.Parse(txtInstallments.Text);

// Step 2: Calculate remaining amount after down payment
decimal remainingAmount = totalAmount - downPayment;

// Step 3: Divide remaining amount by number of installments
decimal installmentAmount = remainingAmount / installments;

// Step 4: Display result
txtInstallmentAmount.Text = $"PKR {installmentAmount:N2}";
```

**Formula:** `InstallmentAmount = (TotalAmount - DownPayment) / NumberOfInstallments`

**Example:**
- Total Amount: PKR 1,000,000
- Down Payment: PKR 200,000
- Number of Installments: 10
- **Remaining = 1,000,000 - 200,000 = 800,000**
- **Installment Amount = 800,000 / 10 = PKR 80,000**

**Validation:**
```csharp
if (downPayment >= totalAmount)
{
    // Error: Down payment cannot be >= total amount
}
```

---

## 📁 **Pages/ReceivablesAgingReportPage.xaml.cs**

### **UpdateSummaryCards()** - Summary Totals

**Purpose:** Sum up all customers' aging amounts to show totals.

**Key Calculations:**

```csharp
// Sum all customers' amounts in each aging bucket
var current = _agingReport.Sum(r => r.Current);
var days31to60 = _agingReport.Sum(r => r.Days31to60);
var days61to90 = _agingReport.Sum(r => r.Days61to90);
var over90 = _agingReport.Sum(r => r.Over90);
```

**Formula:** `Total = Σ(CustomerAmount) for all customers in category`

**Example:**
- Customer A: Current = 10,000, Days31to60 = 5,000
- Customer B: Current = 15,000, Days31to60 = 8,000
- **Total Current = 10,000 + 15,000 = 25,000**
- **Total Days31to60 = 5,000 + 8,000 = 13,000**

---

## 📁 **Pages/LedgerViewPage.xaml.cs**

### **UpdateLedgerView()** - Display Calculations

**Purpose:** Display calculated summary values (no new calculations, just formatting).

**Key Operations:**

```csharp
// Get pre-calculated summary from LedgerDataAccess
var summary = LedgerDataAccess.GetLedgerSummary(selectedCustomer.PartyId);

// Format and display (calculations already done in LedgerDataAccess)
txtRunningBalance.Text = $"PKR {summary.RunningBalance:N2}";
txtOutstandingAmount.Text = $"PKR {summary.OutstandingAmount:N2}";
txtTotalCredit.Text = $"PKR {summary.TotalCredit:N2}";
```

**Note:** This file doesn't perform calculations, it only displays results from `LedgerDataAccess.GetLedgerSummary()`.

---

## 🔢 **Common Calculation Patterns**

### **Pattern 1: Incremental Balance**
```csharp
decimal balance = 0;
balance += debit;    // Add
balance -= credit;    // Subtract
```

### **Pattern 2: Aggregation (Sum)**
```csharp
decimal total = items.Sum(x => x.Amount);
// LINQ Sum() adds all values
```

### **Pattern 3: Conditional Calculation**
```csharp
decimal result = condition ? value1 : value2;
// If condition is true, use value1, else value2
```

### **Pattern 4: Absolute Value**
```csharp
decimal positive = Math.Abs(negativeValue);
// Converts -40,000 to 40,000
```

### **Pattern 5: Minimum Value**
```csharp
decimal min = Math.Min(value1, value2);
// Returns the smaller of two values
```

---

## 📊 **Calculation Flow Diagram**

```
Transaction Entry
    ↓
GetLedgerEntriesByPartyId()
    ↓
Calculate Running Balance (incremental)
    ↓
GetLedgerSummary()
    ↓
Calculate: RunningBalance, OutstandingAmount, TotalCredit, TotalDebit
    ↓
Display in UI
```

---

## 🎯 **Key Concepts**

### **1. Debit vs Credit**
- **Debit** = Money owed TO you (increases receivable balance)
- **Credit** = Money received FROM customer (decreases receivable balance)

### **2. Running Balance**
- Calculated **incrementally** (one transaction at a time)
- Must process transactions **in chronological order**
- Formula: `New Balance = Previous Balance + Debit - Credit`

### **3. Outstanding Amount**
- Only counts **positive balances** (customer owes you)
- Negative balance = customer has credit (overpaid)

### **4. Aging Categories**
- **Current (0-30 days)**: Recent invoices
- **31-60 Days**: Slightly overdue
- **61-90 Days**: Moderately overdue
- **Over 90 Days**: Severely overdue

### **5. Opening Balance**
- Calculated using **SQL aggregation** (faster for large datasets)
- Sums all transactions **before** a specific date

---

## 💡 **Practice Examples**

### **Example 1: Simple Ledger**
```
Transaction 1: Debit PKR 50,000
  → Balance = 0 + 50,000 = 50,000

Transaction 2: Credit PKR 20,000
  → Balance = 50,000 - 20,000 = 30,000

Transaction 3: Debit PKR 10,000
  → Balance = 30,000 + 10,000 = 40,000

Final: Running Balance = 40,000
       Outstanding Amount = 40,000 (positive)
```

### **Example 2: Payment Plan**
```
Total Amount: PKR 1,000,000
Down Payment: PKR 200,000
Installments: 12

Remaining = 1,000,000 - 200,000 = 800,000
Installment = 800,000 / 12 = PKR 66,666.67
```

### **Example 3: Aging Report**
```
Debit 1: PKR 50,000 (45 days old)
  → Days31to60 = 50,000

Credit: PKR 20,000
  → Balance = 30,000

Debit 2: PKR 30,000 (15 days old)
  → Current = 30,000

Total Outstanding = 60,000
```

---

## ✅ **Summary**

1. **LedgerDataAccess.cs**: Core calculation engine
   - Running balance (incremental)
   - Summary statistics (aggregation)
   - Aging analysis (categorization)

2. **CustomerStatementsPage.xaml.cs**: Statement generation
   - Opening balance (SQL)
   - Running balance (incremental)
   - Closing balance (final value)

3. **Page48Page.xaml.cs**: Payment plans
   - Installment calculation (division)

4. **ReceivablesAgingReportPage.xaml.cs**: Summary totals
   - Aggregation (sum)

5. **LedgerViewPage.xaml.cs**: Display only
   - No calculations, just formatting

---

**Remember:** All financial calculations use `decimal` type (not `double` or `float`) for precision!

