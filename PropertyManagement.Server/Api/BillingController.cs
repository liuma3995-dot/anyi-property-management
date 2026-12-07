using PropertyManagement.Server.Api.Middleware;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Web.Http;
using PropertyManagement.Contract.Common;
using PropertyManagement.Contract.Finance;
using PropertyManagement.Server.Services;

namespace PropertyManagement.Server.Api
{
    /// <summary>财务-账单端点（D4-1/D4-5，UC-FIN-001/002/007/008，FL-FIN-01）。</summary>
    [RoutePrefix("api/v1/billing")]
    public class BillingController : ApiController
    {
        private readonly BillingService _billing;

        public BillingController()
        {
            _billing = new BillingService();
        }

        // ---------- 收费项目 ----------
        [HttpGet]
        [Route("charge-items")]
        public ApiResponse<List<ChargeItemDto>> ListChargeItems(string keyword = null, string category = null)
        {
            return ApiResponse<List<ChargeItemDto>>.Ok(_billing.ListChargeItems(keyword, category));
        }

        [HttpPost]
        [Route("charge-items")]
        public ApiResponse<ChargeItemDto> CreateChargeItem(ChargeItemRequest request)
        {
            return ApiResponse<ChargeItemDto>.Ok(_billing.CreateChargeItem(request, GetUsername(), GetIp()));
        }

        [HttpPut]
        [Route("charge-items/{id:int}")]
        public ApiResponse<ChargeItemDto> UpdateChargeItem(int id, ChargeItemRequest request)
        {
            return ApiResponse<ChargeItemDto>.Ok(_billing.UpdateChargeItem(id, request, GetUsername(), GetIp()));
        }

        [HttpDelete]
        [Route("charge-items/{id:int}")]
        public ApiResponse<object> DeleteChargeItem(int id)
        {
            _billing.DeleteChargeItem(id, GetUsername(), GetIp());
            return ApiResponse<object>.Ok(null);
        }

        // ---------- 计费周期 ----------
        [HttpGet]
        [Route("cycles")]
        public ApiResponse<List<BillingCycleDto>> ListCycles()
        {
            return ApiResponse<List<BillingCycleDto>>.Ok(_billing.ListCycles());
        }

        [HttpPost]
        [Route("cycles")]
        public ApiResponse<BillingCycleDto> CreateCycle(BillingCycleRequest request)
        {
            return ApiResponse<BillingCycleDto>.Ok(_billing.CreateCycle(request));
        }

        [HttpPut]
        [Route("cycles/{id:int}")]
        public ApiResponse<BillingCycleDto> UpdateCycle(int id, BillingCycleRequest request)
        {
            return ApiResponse<BillingCycleDto>.Ok(_billing.UpdateCycle(id, request));
        }

        [HttpDelete]
        [Route("cycles/{id:int}")]
        public ApiResponse<object> DeleteCycle(int id)
        {
            _billing.DeleteCycle(id);
            return ApiResponse<object>.Ok(null);
        }

        // ---------- 账单生成/发布/失败重推 ----------
        [HttpPost]
        [Route("bills/generate")]
        public ApiResponse<BillGenerateLogDto> GenerateBill(BillGenerateRequest request)
        {
            return ApiResponse<BillGenerateLogDto>.Ok(_billing.GenerateBill(request, GetUsername(), GetIp()));
        }

        /// <summary>
        /// CHG-v1.1.2-26：出账试算（只读）—— 按价目表规格自动匹配并试算金额，供「出账预演」。
        /// </summary>
        [HttpPost]
        [Route("bills/preview")]
        public ApiResponse<BillPreviewResult> PreviewBills(BillPreviewRequest request)
        {
            return ApiResponse<BillPreviewResult>.Ok(_billing.PreviewBills(request));
        }

        [HttpPost]
        [Route("bills/publish")]
        public ApiResponse<BillGenerateLogDto> PublishBills(BillPublishRequest request)
        {
            return ApiResponse<BillGenerateLogDto>.Ok(_billing.PublishBills(request, GetUsername(), GetIp()));
        }

        [HttpPost]
        [Route("bills/generate-logs/{id:int}/retry")]
        public ApiResponse<BillGenerateLogDto> RetryFailures(int id, BillRetryRequest request)
        {
            request = request ?? new BillRetryRequest { BatchId = id };
            request.BatchId = id;
            return ApiResponse<BillGenerateLogDto>.Ok(_billing.RetryFailures(request, GetUsername(), GetIp()));
        }

        [HttpGet]
        /// <summary>账单生成批次列表（CHG-M4-10：PG-FIN-02 批次工作台）。</summary>
        [Route("bills/generate-logs")]
        public ApiResponse<List<BillBatchDto>> ListGenerateLogs()
        {
            return ApiResponse<List<BillBatchDto>>.Ok(_billing.QueryGenerateLogs());
        }

        [HttpPost]
        [Route("bills/generate-logs/delete")]
        public ApiResponse<object> DeleteBatch(BillBatchDeleteRequest request)
        {
            if (request == null || request.BatchId <= 0)
            {
                throw ApiException.BadRequest("批次不能为空");
            }
            _billing.DeleteBillBatch(request.BatchId, GetUsername(), GetIp());
            return ApiResponse<object>.Ok(null);
        }

        /// <summary>
        /// 账单级删除（CHG-v2.0.0-02，负责人 2026-10-11 裁定 1.A/2.A）：
        /// 批次内按缴费对象勾选删除指定账单 —— 物理清空账单行及其下游关联数据
        /// （收款/收据、退款·减免·调整、欠费台账催缴与移出台账留痕、账单状态留痕、已结清归档标记）；
        /// 批次内账单被删空时批次一并清空。
        /// </summary>
        [HttpPost]
        [Route("bills/delete")]
        public ApiResponse<BillBillsDeleteResultDto> DeleteBills(BillBillsDeleteRequest request)
        {
            return ApiResponse<BillBillsDeleteResultDto>.Ok(
                _billing.DeleteBatchBills(request, GetUsername(), GetIp()));
        }

        [Route("bills/generate-logs/{id:int}")]
        public ApiResponse<BillGenerateLogDto> GetGenerateLog(int id)
        {
            return ApiResponse<BillGenerateLogDto>.Ok(_billing.GetGenerateLog(id));
        }

        [HttpGet]
        [Route("bills/generate-logs/{id:int}/failures")]
        public ApiResponse<List<BillFailureDto>> ListFailures(int id)
        {
            return ApiResponse<List<BillFailureDto>>.Ok(_billing.ListFailures(id));
        }

        [HttpGet]
        [Route("bills/generate-logs/{id:int}/drafts")]
        public ApiResponse<List<BillListItemDto>> ListDrafts(int id)
        {
            return ApiResponse<List<BillListItemDto>>.Ok(_billing.ListDrafts(id));
        }

        [HttpGet]
        [Route("bills/generate-logs/{id:int}/published")]
        public ApiResponse<List<BillListItemDto>> ListPublished(int id)
        {
            return ApiResponse<List<BillListItemDto>>.Ok(_billing.ListPublished(id));
        }

        /// <summary>
        /// CHG-v2.0.0-17：批次内**全部在用账单（含草稿）** —— 「删除账单」子窗口的清单来源。
        /// 与 /published 的唯一差别是不再排除草稿（status = 5），使草稿批次也能逐条勾选删除。
        /// </summary>
        [HttpGet]
        [Route("bills/generate-logs/{id:int}/bills")]
        public ApiResponse<List<BillListItemDto>> ListLiveBills(int id)
        {
            return ApiResponse<List<BillListItemDto>>.Ok(_billing.ListLiveBills(id));
        }

        /// <summary>
        /// CHG-v1.1.0-10：生成账单「缴费对象」候选查询（kind=property|parking，keyword 可空）。
        /// 只读接口：房产口径隐藏未绑定有效业主的房产并回传隐藏数量；车位口径全部返回。
        /// </summary>
        [HttpGet]
        [Route("bill-objects")]
        public ApiResponse<BillObjectQueryResult> QueryBillObjects([FromUri] BillObjectQueryRequest request)
        {
            return ApiResponse<BillObjectQueryResult>.Ok(_billing.QueryBillObjects(request));
        }

        /// <summary>CHG-v1.1.0-10：草稿批次既有缴费对象（批次编辑回填）。</summary>
        [HttpGet]
        [Route("bills/generate-logs/{id:int}/objects")]
        public ApiResponse<BillObjectSelectionDto> GetBatchObjects(int id)
        {
            return ApiResponse<BillObjectSelectionDto>.Ok(_billing.GetBatchBillObjects(id));
        }

        // ---------- 账单列表/统计/欠费 ----------
        [HttpGet]
        [Route("bills")]
        public ApiResponse<PageResult<BillListItemDto>> QueryBills([FromUri] BillQueryRequest request)
        {
            return ApiResponse<PageResult<BillListItemDto>>.Ok(_billing.QueryBills(request));
        }

        /// <summary>v2.3.0：收费候选缴费对象（服务端聚合检索 + 分页）。</summary>
        [HttpGet]
        [Route("bill-payers")]
        public ApiResponse<PageResult<BillPayerOptionDto>> QueryBillPayerOptions([FromUri] BillPayerQueryRequest request)
        {
            return ApiResponse<PageResult<BillPayerOptionDto>>.Ok(_billing.QueryBillPayerOptions(request));
        }

        [HttpGet]
        [Route("bills/arrears")]
        public ApiResponse<PageResult<ArrearDto>> QueryArrears([FromUri] BillQueryRequest request)
        {
            return ApiResponse<PageResult<ArrearDto>>.Ok(_billing.QueryArrears(request));
        }

        [HttpPost]
        [Route("bills/remind")]
        public ApiResponse<object> RecordRemind(ArrearRemindRequest request)
        {
            _billing.RecordRemind(request, GetUsername(), GetIp());
            return ApiResponse<object>.Ok(null);
        }

        [HttpDelete]
        [Route("bills/{id:int}")]
        public ApiResponse<object> DeleteBill(int id)
        {
            _billing.DeleteArrearBill(id, GetUsername(), GetIp());
            return ApiResponse<object>.Ok(null);
        }

        // ---------- 欠费台账「移出台账」（CHG-v1.1.2-03） ----------
        /// <summary>移出台账（单条/批量）：只影响欠费台账可见性，不软删账单、不影响其它模块。</summary>
        [HttpPost]
        [Route("bills/arrears/dismiss")]
        public ApiResponse<int> DismissArrears(ArrearDismissRequest request) =>
            ApiResponse<int>.Ok(_billing.DismissArrears(request, GetUsername(), GetIp()));

        /// <summary>已移出台账的记录（可恢复）。</summary>
        [HttpGet]
        [Route("bills/arrears/dismissed")]
        public ApiResponse<List<ArrearDismissDto>> QueryDismissedArrears() =>
            ApiResponse<List<ArrearDismissDto>>.Ok(_billing.QueryDismissedArrears());

        /// <summary>恢复台账：删除剔除记录，账单重新出现在欠费台账。</summary>
        [HttpPost]
        [Route("bills/arrears/restore")]
        public ApiResponse<int> RestoreArrears(ArrearDismissRequest request) =>
            ApiResponse<int>.Ok(_billing.RestoreArrears(request, GetUsername(), GetIp()));

        /// <summary>
        /// 收款登记「应缴明细」批量删除已结清记录（CHG-v1.2.0-31）：
        /// 归档语义 —— 只把已结清账单从应缴明细列表移除，账单与收款/退款/财务报表/收支明细流水/
        /// 业主档案缴费概况完全不变；未结清记录一律拒绝并在结果里回报原因。
        /// </summary>
        [HttpPost]
        [Route("bills/archive-settled")]
        public ApiResponse<BillArchiveResultDto> ArchiveSettledBills(SettledBillArchiveRequest request) =>
            ApiResponse<BillArchiveResultDto>.Ok(_billing.ArchiveSettledBills(request, GetUsername(), GetIp()));

        /// <summary>操作人（BR-COM-01 / DM-07 §三 审计八列）：从鉴权中间件写入的 OWIN 环境读取。</summary>
        private string GetUsername()
        {
            object value;
            if (Request.Properties.TryGetValue("MS_OwinContext", out value))
            {
                var owinContext = value as Microsoft.Owin.IOwinContext;
                if (owinContext != null)
                {
                    return owinContext.Get<string>(AuthMiddleware.UsernameEnvKey) ?? string.Empty;
                }
            }
            return string.Empty;
        }

        /// <summary>客户端 IP（BR-COM-01 / DM-07 §三 审计八列）。</summary>
        private string GetIp()
        {
            object value;
            if (Request.Properties.TryGetValue("MS_OwinContext", out value))
            {
                var owinContext = value as Microsoft.Owin.IOwinContext;
                if (owinContext != null)
                {
                    return owinContext.Request.RemoteIpAddress;
                }
            }
            return null;
        }

        [HttpGet]
        [Route("statistics/payment")]
        public ApiResponse<PaymentStatisticsDto> GetPaymentStatistics()
        {
            return ApiResponse<PaymentStatisticsDto>.Ok(_billing.GetPaymentStatistics());
        }
    }
}
