using Microsoft.AspNetCore.Mvc;
using Ranalo.Calculator.Logic.Models;
using Ranalo.Configuration;
using Ranalo.DataStore.DataModels;
using Ranalo.Models;
using Ranalo.Services;
using Ranalo.Woocommece.Api.Models;
using Ranalo.Woocommece.Api.Services;

namespace Ranalo.Controllers
{
    [LoadUserSettingsFromCookie]
    public class ContractController : Controller
    {
        private readonly IContractService _contractService;
        private readonly IUserService _userService;
        private readonly ISyncService _syncService;
        public ContractController(IContractService contractService, IUserService userService, ISyncService syncService)
        {
            _contractService = contractService;
            _userService = userService;
            _syncService = syncService;
        }
        [HttpGet]
        [Route("contracts/{page:int?}")]
        public async Task<IActionResult> Index(string searchTerm = "", int page = 1, int pageSize = 10)
        {
            var settings = HttpContext.Items["UserSettings"] as User;
            if (settings == null)
            {
                return RedirectToAction("Index", "Login");
            }
            await SetViewBags(settings, "approver");

            if (settings.RoleId == UserRole.Admin || settings.RoleId == UserRole.Approver)
            {
                var contracts = await _contractService.GetAllContractsAsync(page: page, pageSize: pageSize, searchTerm.Trim());


                ViewData["OrdersStatus"] = "Waiting Approval";
                return View(contracts);
            }

            // Dealer role previously fell through to View() with no model at
            // all, so the view's @foreach (var report in Model.Contracts)
            // threw a NullReferenceException for every dealer.
            var dealerContracts = await _contractService.GetAllContractsByDealerAsync(settings.DealerId, page, pageSize, searchTerm.Trim());

            ViewData["OrdersStatus"] = "Waiting Approval";
            return View(dealerContracts);

        }

        [HttpPost]
        [Route("update-contract")]
        public async Task<IActionResult> UpdateContractDetails(int deviceId, 
            decimal deposit, 
            decimal daily, 
            int term, 
            decimal loan,
            decimal cost,
            decimal totalAmount,
            string firstName,
            decimal? buyingPrice)
        {
            var settings = HttpContext.Items["UserSettings"] as User;
            if (settings == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var contractToUpdate = new ContractInfo()
            {
                ID = deviceId,
                Deposit = deposit,
                Daily = daily,
                TermInMonths = term,
                TotalCost = cost,
                TotalLoan = loan,
                TotalAmount = totalAmount,
                FirstName = firstName,
                RePaymentIntervals = "Daily",
                BuyingPrice = buyingPrice
            };

            var update = await _contractService.UpdateContractAsync(contractToUpdate);

            return RedirectToAction("Index", "Contract");
        }

        [HttpPost]
        [Route("add-contract")]
        public async Task<IActionResult> AddNewContractDetails(string firstName,
            int deviceId,
            int orderId,
            string interval,
            int term,
            decimal cost)
        {
            var settings = HttpContext.Items["UserSettings"] as User;
            if (settings == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var contractToUpdate = new ContractCreateDto()
            {
                AccountNo = deviceId.ToString(),
                FirstName = firstName,
                TotalAmount = cost,
                TermInMonths = term,
                OrderId = orderId
            };

            if (!await _syncService.CreateContractSingle(contractToUpdate))
            {
                TempData["ContractError"] = $"No contract created: either there is no device on account {deviceId} (enrol the device first, or use the device's account number), or account {deviceId} already has an open contract that belongs to another order.";
            }

            return RedirectToAction("Index", "Contract");
        }
        //update-contract

        private async Task SetViewBags(User settings, string backLink)
        {
            ViewBag.BackLink = backLink;
            ViewBag.IsAdmin = settings.RoleId == UserRole.Admin;
            ViewBag.IsApprover = settings.RoleId == UserRole.Approver;
            ViewBag.IsDealer = settings.RoleId == UserRole.Dealer;
            ViewBag.UserName = settings.KnownAs;
            if (settings.RoleId == UserRole.Dealer)
            {
                var dealer = await _userService.GetDealerByUserId(settings.UserId);
                ViewBag.UserName = dealer.CompanyName;
                settings.DealerId = dealer.DealerId;
            }
        }
    }
}
