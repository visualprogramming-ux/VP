# Ledger Page - Database Level Explanation

Complete breakdown of how the Ledger View page works at the database level.

---

## 🔄 **Complete Flow: UI → Database → UI**

```
User Opens Ledger Page
    ↓
1. Load Customers (PartyDataAccess.GetAllParties())
    ↓
2. User Selects Customer
    ↓
3. GetLedgerEntriesByPartyId(partyId) - SQL Query
    ↓
4. Process Results in C# (Calculate Running Balance)
    ↓
5. GetLedgerSummary(partyId) - Uses Step 3 Results
    ↓
6. Display in UI
```

---

## 📊 **Database Tables Involved**

### **Primary Tables:**
1. **`Transactions`** - Stores all financial transactions
2. **`Parties`** - Stores customer/seller information
3. **`Sales`** - Links transactions to buyers/sellers (if PartyId column doesn't exist)

### **Table Structure:**

**Transactions Table:**
```sql
- TransactionId (int, PK)
- Date (datetime)
- Type (nvarchar) -- 'Debit' or 'Credit'
- Amount (decimal)
- Description (nvarchar)
- PartyId (int, FK) -- NEW column (may not exist in older DBs)
- SaleId (int, FK) -- OLD way to link transactions
```

**Parties Table:**
```sql
- PartyId (int, PK)
- Name (nvarchar)
- Type (nvarchar) -- 'Buyer' or 'Seller'
- ...
```

---

## 🔍 **Step-by-Step Database Operations**

### **STEP 1: Check if PartyId Column Exists**

**Purpose:** The database schema evolved. Older databases link transactions through Sales table, newer ones have direct PartyId column.

**SQL Query:**
```sql
SELECT COUNT(*) 
FROM sys.columns 
WHERE object_id = OBJECT_ID('dbo.Transactions') 
  AND name = 'PartyId'
```

**What it does:**
- Checks system catalog (`sys.columns`) to see if `PartyId` column exists
- Returns `1` if exists, `0` if not
- Determines which query path to use

**Result:** `partyIdExists = true` or `false`

---

### **STEP 2: Query Transactions (Two Paths)**

#### **Path A: If PartyId Column EXISTS (New Schema)**

**SQL Query:**
```sql
SELECT 
    t.[TransactionId],
    t.[Date],
    t.[Type],
    t.[Amount],
    t.[Description],
    DATEDIFF(DAY, t.[Date], GETDATE()) as DaysAged
FROM [dbo].[Transactions] t
WHERE t.[PartyId] = @PartyId
ORDER BY t.[Date] ASC, t.[TransactionId] ASC
```

**Parameters:**
- `@PartyId` = Selected customer's ID (e.g., 5)

**What it does:**
1. **Direct Filter:** Gets transactions where `PartyId` matches customer
2. **Calculate Aging:** `DATEDIFF(DAY, t.[Date], GETDATE())` calculates days since transaction
3. **Order:** Sorts by date (oldest first), then TransactionId (for same-date transactions)

**Example Result Set:**
```
TransactionId | Date       | Type   | Amount  | Description              | DaysAged
--------------|------------|--------|---------|--------------------------|----------
1             | 2025-01-01 | Debit  | 50000   | Ref: 1001 - Plot Sale    | 364
2             | 2025-01-15 | Credit | 20000   | Ref: 2001 - Payment     | 350
3             | 2025-02-01 | Debit  | 30000   | Ref: 1002 - Additional   | 333
```

---

#### **Path B: If PartyId Column DOESN'T EXIST (Old Schema)**

**SQL Query:**
```sql
SELECT 
    t.[TransactionId],
    t.[Date],
    t.[Type],
    t.[Amount],
    t.[Description],
    DATEDIFF(DAY, t.[Date], GETDATE()) as DaysAged
FROM [dbo].[Transactions] t
INNER JOIN [dbo].[Sales] s ON t.[SaleId] = s.[SaleId]
WHERE s.[BuyerId] = @PartyId OR s.[SellerId] = @PartyId
ORDER BY t.[Date] ASC, t.[TransactionId] ASC
```

**What it does:**
1. **Join:** Links Transactions to Sales table via `SaleId`
2. **Filter:** Gets transactions where customer is either Buyer OR Seller
3. **Order:** Same chronological ordering

**Why Two Paths?**
- **Backward Compatibility:** Supports older database schemas
- **Flexibility:** Works with both old and new database structures

---

### **STEP 3: Process Results in C# (Calculate Running Balance)**

**Database returns:** Raw transaction data (no balance calculated)

**C# Processing:**
```csharp
decimal runningBalance = 0;  // Start with zero

while (reader.Read())  // For each transaction from database
{
    // Read data from database
    string transactionType = reader.GetString("Type");
    decimal amount = reader.GetDecimal("Amount");
    
    // Calculate Debit/Credit
    if (transactionType == "Debit")
    {
        debit = amount;
        runningBalance += amount;  // ADD to balance
    }
    else if (transactionType == "Credit")
    {
        credit = amount;
        runningBalance -= amount;  // SUBTRACT from balance
    }
    
    // Store calculated balance
    Balance = runningBalance;
}
```

**Why Calculate in C#?**
- **Incremental Calculation:** Running balance depends on previous transactions
- **SQL Limitation:** Hard to do running totals efficiently in SQL Server (without window functions)
- **Flexibility:** Easier to handle business logic in C#

**Example Processing:**
```
Transaction 1: Debit 50,000
  → runningBalance = 0 + 50,000 = 50,000
  → Store: Balance = 50,000

Transaction 2: Credit 20,000
  → runningBalance = 50,000 - 20,000 = 30,000
  → Store: Balance = 30,000

Transaction 3: Debit 30,000
  → runningBalance = 30,000 + 30,000 = 60,000
  → Store: Balance = 60,000
```

---

### **STEP 4: Calculate Summary (GetLedgerSummary)**

**Uses:** Results from Step 3 (already calculated)

**C# Calculations:**
```csharp
// Get final balance (last entry)
decimal runningBalance = entries.Last().Balance;

// Outstanding = Only if negative (customer owes money)
decimal outstandingAmount = runningBalance < 0 
    ? Math.Abs(runningBalance)  // Convert -40,000 to 40,000
    : 0;

// Sum all credits
decimal totalCredit = entries.Sum(e => e.Credit);

// Sum all debits
decimal totalDebit = entries.Sum(e => e.Debit);
```

**No Additional SQL:** All calculations done in memory using LINQ

---

## 🗄️ **Database Query Breakdown**

### **Query 1: Get All Transactions for Customer**

**Execution Plan:**
```
1. SQL Server receives query with @PartyId parameter
2. If PartyId column exists:
   - Uses INDEX on Transactions.PartyId (if exists)
   - Filters: WHERE PartyId = @PartyId
3. If PartyId doesn't exist:
   - Joins Transactions → Sales
   - Filters: WHERE BuyerId = @PartyId OR SellerId = @PartyId
4. Calculates: DATEDIFF(DAY, Date, GETDATE())
5. Sorts: ORDER BY Date ASC, TransactionId ASC
6. Returns result set to C# application
```

**Performance:**
- **Index Usage:** If `PartyId` has index, query is fast
- **Join Cost:** Old schema requires JOIN (slightly slower)
- **Sorting:** ORDER BY ensures chronological processing

---

### **Query 2: Reference Extraction (C# Processing)**

**Not a Database Query!** Done in C# after reading data:

```csharp
// Extract reference from description
// Format: "Ref: 8000 - Paid via credit for P001"
if (description.StartsWith("Ref:", StringComparison.OrdinalIgnoreCase))
{
    int dashIndex = description.IndexOf(" - ");
    if (dashIndex > 0)
    {
        reference = description.Substring(4, dashIndex - 4).Trim();
        // Extracts "8000" from "Ref: 8000 - Paid via credit for P001"
    }
}
```

**Why in C#?**
- String manipulation is easier in C#
- No need for complex SQL string functions
- Better performance for small datasets

---

## 📈 **Data Flow Diagram**

```
┌─────────────────┐
│  User Interface │
│  (LedgerView)   │
└────────┬────────┘
         │
         │ 1. Calls GetLedgerEntriesByPartyId(5)
         ↓
┌─────────────────────────────┐
│  LedgerDataAccess.cs        │
│                             │
│  Step 1: Check Schema       │
│  SELECT COUNT(*) FROM       │
│  sys.columns WHERE...       │
└────────┬────────────────────┘
         │
         │ 2. Determines Query Path
         ↓
┌─────────────────────────────┐
│  SQL Server Database        │
│                             │
│  Query:                     │
│  SELECT TransactionId,      │
│         Date, Type,         │
│         Amount,             │
│         Description,        │
│         DATEDIFF(...)        │
│  FROM Transactions          │
│  WHERE PartyId = 5          │
│  ORDER BY Date ASC          │
└────────┬────────────────────┘
         │
         │ 3. Returns Result Set
         ↓
┌─────────────────────────────┐
│  C# Processing              │
│                             │
│  - Read each row            │
│  - Calculate running balance│
│  - Extract reference        │
│  - Format aging             │
└────────┬────────────────────┘
         │
         │ 4. Returns List<LedgerEntryInfo>
         ↓
┌─────────────────────────────┐
│  GetLedgerSummary()         │
│                             │
│  - Get last balance         │
│  - Calculate outstanding    │
│  - Sum credits/debits       │
└────────┬────────────────────┘
         │
         │ 5. Returns Summary
         ↓
┌─────────────────┐
│  Display in UI  │
└─────────────────┘
```

---

## 🔢 **Key Database Operations**

### **1. Schema Detection**
```sql
-- Checks if column exists (runs once per method call)
SELECT COUNT(*) 
FROM sys.columns 
WHERE object_id = OBJECT_ID('dbo.Transactions') 
  AND name = 'PartyId'
```

### **2. Transaction Retrieval**
```sql
-- Main query (runs once per customer selection)
SELECT 
    TransactionId, Date, Type, Amount, Description,
    DATEDIFF(DAY, Date, GETDATE()) as DaysAged
FROM Transactions
WHERE PartyId = @PartyId
ORDER BY Date ASC, TransactionId ASC
```

### **3. Date Calculation (SQL)**
```sql
DATEDIFF(DAY, t.[Date], GETDATE())
```
- Calculates days between transaction date and today
- Used for aging analysis
- Example: Transaction on 2024-01-01, today is 2025-01-01 → 365 days

---

## 💾 **What Happens in Memory (C#)**

### **After SQL Returns Data:**

1. **Read Result Set:**
   ```csharp
   while (reader.Read())  // Loop through each row
   {
       // Read column values
       int transactionId = reader.GetInt32("TransactionId");
       DateTime date = reader.GetDateTime("Date");
       string type = reader.GetString("Type");
       decimal amount = reader.GetDecimal("Amount");
   }
   ```

2. **Calculate Running Balance:**
   ```csharp
   decimal runningBalance = 0;
   if (type == "Debit")
       runningBalance += amount;  // Add
   else if (type == "Credit")
       runningBalance -= amount;   // Subtract
   ```

3. **Extract Reference:**
   ```csharp
   // Parse "Ref: 8000 - Description" → "8000"
   string reference = ExtractFromDescription(description);
   ```

4. **Format Aging:**
   ```csharp
   string aging = $"{daysAged} days";
   ```

5. **Store in List:**
   ```csharp
   entries.Add(new LedgerEntryInfo {
       TransactionId = transactionId,
       Date = date,
       Debit = debit,
       Credit = credit,
       Balance = runningBalance,  // Calculated!
       Aging = aging
   });
   ```

---

## 🎯 **Performance Considerations**

### **Database Level:**
- **Index on PartyId:** Speeds up WHERE clause filtering
- **Index on Date:** Speeds up ORDER BY sorting
- **Join Cost:** Old schema requires JOIN (slightly slower)

### **Application Level:**
- **Single Query:** All transactions fetched in one query (efficient)
- **In-Memory Processing:** Balance calculation done in C# (fast for small datasets)
- **No N+1 Problem:** One query, not one per transaction

### **Optimization Opportunities:**
1. **Add Index:** `CREATE INDEX IX_Transactions_PartyId ON Transactions(PartyId)`
2. **Add Index:** `CREATE INDEX IX_Transactions_Date ON Transactions(Date)`
3. **Use SQL Window Functions:** Could calculate running balance in SQL (more complex)

---

## 📋 **Summary**

### **Database Does:**
- ✅ Stores transaction data
- ✅ Filters transactions by customer
- ✅ Calculates days aged (DATEDIFF)
- ✅ Sorts transactions chronologically
- ✅ Returns raw transaction data

### **C# Application Does:**
- ✅ Calculates running balance (incremental)
- ✅ Separates Debit/Credit columns
- ✅ Extracts reference from description
- ✅ Formats aging display
- ✅ Calculates summary statistics (Sum, Last, etc.)

### **Key Points:**
1. **Two Query Paths:** Supports old and new database schemas
2. **Schema Detection:** Checks for PartyId column existence
3. **Incremental Calculation:** Running balance calculated row-by-row in C#
4. **Single Query:** All transactions fetched at once (efficient)
5. **Chronological Order:** Critical for correct balance calculation

---

## 🔍 **Example: Complete Database Interaction**

**User selects customer with PartyId = 5**

**Database Query Executed:**
```sql
SELECT 
    t.[TransactionId],
    t.[Date],
    t.[Type],
    t.[Amount],
    t.[Description],
    DATEDIFF(DAY, t.[Date], GETDATE()) as DaysAged
FROM [dbo].[Transactions] t
WHERE t.[PartyId] = 5
ORDER BY t.[Date] ASC, t.[TransactionId] ASC
```

**Database Returns:**
```
Row 1: TransactionId=1, Date=2025-01-01, Type='Debit', Amount=50000, Description='Ref: 1001 - Plot Sale', DaysAged=364
Row 2: TransactionId=2, Date=2025-01-15, Type='Credit', Amount=20000, Description='Ref: 2001 - Payment', DaysAged=350
Row 3: TransactionId=3, Date=2025-02-01, Type='Debit', Amount=30000, Description='Ref: 1002 - Additional', DaysAged=333
```

**C# Processing:**
```
Row 1: Debit 50,000 → Balance = 50,000
Row 2: Credit 20,000 → Balance = 30,000
Row 3: Debit 30,000 → Balance = 60,000
```

**Final Display:**
- Running Balance: PKR 60,000.00
- Outstanding Amount: PKR 60,000.00
- Total Credit: PKR 20,000.00
- Total Debit: PKR 80,000.00

---

**This is how the ledger page works at the database level!** 🎯

