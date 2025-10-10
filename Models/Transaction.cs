namespace CoreLink.Models
{
    public class Transaction
    {
        public int Id { get; set; }
        public string TransactionNumber { get; set; } = string.Empty;
        public DateTime TransactionDate { get; set; } = DateTime.Now;

        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;

        public float Subtotal { get; set; }
        public float Tax { get; set; }
        public float Discount { get; set; }
        public float Total { get; set; }

        public int UserId { get; set; }

        public User Cashier { get; set; } = null!;

        public ICollection<Sale> Sales { get; set; } = new List<Sale>();
    }
}
