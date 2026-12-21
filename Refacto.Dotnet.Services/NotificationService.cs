using Refacto.Dotnet.Services.Contracts;

namespace Refacto.Dotnet.Services
{
    // WARN: Should not be changed during the exercise
    internal class NotificationService : INotificationService
    {
        public void SendDelayNotification(int leadTime, string productName)
        {
        }

        public void SendOutOfStockNotification(string productName)
        {
        }

        public void SendExpirationNotification(string productName, DateTime expiryDate)
        {
        }
    }
}
