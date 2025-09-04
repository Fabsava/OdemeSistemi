namespace BusinessLayer.Utils;

public class InstallmentCalculator
{
    public sealed class Row
    {
        public int No { get; set; }
        public DateTime DueDate { get; set; }
        public decimal Principal { get; set; } // ana para
        public decimal Interest { get; set; }  // faiz
        public decimal Fee { get; set; }       // taksit başı ücret
        public decimal Total => Principal + Interest + Fee;
    }

    public static IReadOnlyList<Row> BuildAmortizedSchedule(
        decimal principal,
        decimal monthlyRate,    
        int count,
        decimal feePerInstallment,
        DateTime firstDueDate)
    {
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        if (principal < 0) principal = 0;

        // % gelmişse normalize et (1.50 => 0.015)
        var r = monthlyRate;
        if (r > 1m) r /= 100m;
        if (r < 0m) r = 0m;

        var rows = new List<Row>(count);
        var remain = principal;

        var pmtExFee = (r == 0m)
            ? Math.Round(principal / count, 2)
            : Math.Round(principal * r / (1 - (decimal)Math.Pow((double)(1 + r), -count)), 2);

        var due = firstDueDate;

        for (int i = 1; i <= count; i++)
        {
            var interest = Math.Round(remain * r, 2);
            var principalPart = Math.Round(pmtExFee - interest, 2);

            if (i == count) principalPart = Math.Round(remain, 2);

            rows.Add(new Row
            {
                No = i,
                DueDate = due,
                Principal = principalPart,
                Interest = interest,
                Fee = feePerInstallment
            });

            remain = Math.Round(remain - principalPart, 2);
            due = due.AddMonths(1);
        }

        return rows;
    }

}