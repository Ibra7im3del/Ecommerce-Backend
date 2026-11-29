using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.DTOs
{
    public class ShippingAddressDto
    {
        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        [Required, MaxLength(500)]
        public string Street { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string City { get; set; } = string.Empty;

        [MaxLength(100)]
        public string State { get; set; } = string.Empty;

        [MaxLength(20)]
        public string ZipCode { get; set; } = string.Empty;

        [MaxLength(100)]
        public string Country { get; set; } = "Egypt";
    }

    // السيرفر مبيستقبلش سعر ولا اسم ولا صورة: بياخدهم من الداتابيز بالـ ProductId
    public class OrderItemCreateDto
    {
        [Range(1, int.MaxValue)]
        public int ProductId { get; set; }

        [Range(1, 100)]
        public int Quantity { get; set; }
    }

    public class CardPaymentDto
    {
        [Required, MaxLength(100)]
        public string CardHolder { get; set; } = string.Empty;

        [Required, StringLength(23, MinimumLength = 13)]
        public string CardNumber { get; set; } = string.Empty;

        [Range(1, 12)]
        public int ExpiryMonth { get; set; }

        [Range(0, 2100)]
        public int ExpiryYear { get; set; }

        [Required, StringLength(4, MinimumLength = 3)]
        public string Cvv { get; set; } = string.Empty;
    }

    public class OrderCreateDto
    {
        [Required]
        public ShippingAddressDto ShippingAddress { get; set; } = new();

        [Required, StringLength(20, MinimumLength = 7)]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required, MinLength(1)]
        public List<OrderItemCreateDto> Items { get; set; } = new();

        // "CashOnDelivery" أو "Card"
        public string PaymentMethod { get; set; } = "CashOnDelivery";

        // مطلوب بس لو PaymentMethod = Card
        public CardPaymentDto? Card { get; set; }
    }

    public class OrderItemDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string PictureUrl { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }
    }

    public class OrderDto
    {
        public int Id { get; set; }
        public DateTime OrderDate { get; set; }
        public string BuyerEmail { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public string PhoneNumber { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;
        public string CardBrand { get; set; } = string.Empty;
        public string CardLast4 { get; set; } = string.Empty;
        public ShippingAddressDto ShipToAddress { get; set; } = new();
        public List<OrderItemDto> Items { get; set; } = new();
    }

    public class UpdateOrderStatusDto
    {
        [Required]
        public string Status { get; set; } = string.Empty;
    }
}
