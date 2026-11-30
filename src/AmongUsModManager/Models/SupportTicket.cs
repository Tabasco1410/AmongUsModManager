using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;

namespace AmongUsModManager.Models
{
    public class SupportTicketReference
    {
        public string TicketId { get; set; } = "";
        public string Category { get; set; } = "";
        public string Subject { get; set; } = "";
        public string Status { get; set; } = "open";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    public class SupportTicketMessage
    {
        public string Id { get; set; } = "";
        public string Sender { get; set; } = "";
        public string Body { get; set; } = "";
        public DateTime? CreatedAt { get; set; }

        public string SenderLabel => Sender == "admin" ? "管理者" : "自分";
        public string CreatedAtLabel => CreatedAt?.ToLocalTime().ToString("g") ?? "";
        public Visibility AdminBubbleVisibility => Sender == "admin" ? Visibility.Visible : Visibility.Collapsed;
        public Visibility UserBubbleVisibility => Sender == "admin" ? Visibility.Collapsed : Visibility.Visible;
    }

    public class SupportTicketThread
    {
        public SupportTicketReference Ticket { get; set; } = new();
        public List<SupportTicketMessage> Messages { get; set; } = new();
        public bool MessagesChanged { get; set; } = true;
    }

    public class CreatedSupportTicket
    {
        public string TicketId { get; set; } = "";
    }
}
