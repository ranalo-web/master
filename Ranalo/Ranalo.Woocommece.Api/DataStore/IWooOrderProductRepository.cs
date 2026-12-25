using Ranalo.Woocommece.Api.Models;

namespace Ranalo.Woocommece.Api.DataStore
{
    public interface IWooOrderProductRepository
    {
        Task<IEnumerable<OrderProduct>> GetAllAsync();
        Task<OrderProduct?> GetByIdAsync(int id);
        Task<IEnumerable<OrderProduct>?> GetByProductsForOrderIdAsync(int orderId);
        Task<OrderProduct?> GetLastCreatedProductOrderAsync();
        Task<int> InsertAsync(OrderProduct product);
        Task<int> InsertImageDetailsAsync(long orderId, ImagesMetadata imageDetail);
        Task InsertMetaDataAsync(UserMetaData metaData);
        Task InsertNextOfKinAsync(Contact nextOfKin);
        Task InsertNextOfKin2Async(Contact nextOfKin);
        Task<List<ContractCreateDto>> GetContractEligibleOrders();
        // Every order carrying this deposit code (DepositCodeSharingRule).
        Task<List<Ranalo.Woocommece.Api.Services.OrderWithCode>> GetOrdersWithDepositCodeAsync(string mpesaCode);
        Task<ContractCreateDto?> GetContractEligibleOrder(long orderId);
        Task<List<ContractCreateDto>> GetContractEligibleOrdersForAccount(long accountNo);
    }
}