using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using PropertyManagement.Client.Services;
using PropertyManagement.Contract.Common;
using PropertyManagement.Contract.Enums;
using PropertyManagement.Contract.Finance;
// 页面 VM 自身有 RefundType 属性（当前页签），会遮蔽同名枚举 —— 这里用别名指向契约枚举
using RefundTypeEnum = PropertyManagement.Contract.Enums.RefundType;

namespace PropertyManagement.Client.ViewModels
{
    /// <summary>退款/减免/调整记录行（PG-FIN-04，T4F-4-1：类型标签/关联房产/状态/当前节点/附件）。</summary>
    public class RefundRow : ObservableObject
    {
        public RefundAdjustmentDto Dto { get; set; }

        /// <summary>CHG-v1.1.2-41：导出本单据 PDF（留档/审计追溯），由页面 VM 注入。</summary>
        public IAsyncRelayCommand ExportCommand { get; set; }

        /// <summary>
        /// CHG-v1.4.0-01 初版；CHG-v1.5.0-01 放开为全部记录可删，由页面 VM 注入。
        /// </summary>
        public IAsyncRelayCommand DeleteCommand { get; set; }

        private bool _isChecked;

        /// <summary>CHG-v1.5.0-01：批量删除勾选（记录表只读 DataGrid，勾选由点击显式写回）。</summary>
        public bool IsChecked
        {
            get { return _isChecked; }
            set { SetProperty(ref _isChecked, value); }
        }

        /// <summary>CHG-v1.5.0-01：全部记录可删除。</summary>
        public bool CanDelete { get { return true; } }

        /// <summary>删除入口悬停说明（按记录类型说明是否影响账面金额）。</summary>
        public string DeleteTipText
        {
            get
            {
                switch (Dto.RefundType)
                {
                    case RefundType.Adjustment:
                        return "删除这条调整记录：财务报表与收支明细流水同步移除该金额，并回退关联账单的实缴（软删留痕，可一键清理回收）";
                    case RefundType.Refund:
                        return "删除这条退款记录：仅从本列表移除，财务报表与收支明细流水的金额数字不受影响（软删留痕，可一键清理回收）";
                    default:
                        return "删除这条减免记录：仅从本列表移除，账面金额不受影响（软删留痕，可一键清理回收）";
                }
            }
        }

        /// <summary>记录表「经办人」列（旧数据可为空）。</summary>
        public string OperatorText
        {
            get { return string.IsNullOrWhiteSpace(Dto.OperatorName) ? "—" : Dto.OperatorName.Trim(); }
        }

        public string TypeText
        {
            get
            {
                switch (Dto.RefundType)
                {
                    case RefundType.Refund: return "退款";
                    case RefundType.Discount: return "减免";
                    default: return "调整";
                }
            }
        }

        public Brush TypeBrush
        {
            get
            {
                switch (Dto.RefundType)
                {
                    case RefundType.Refund: return Br("#D64545");
                    case RefundType.Discount: return Br("#12805C");
                    default: return Br("#7A5AF8");
                }
            }
        }

        public Brush TypeBg
        {
            get
            {
                switch (Dto.RefundType)
                {
                    case RefundType.Refund: return Br("#FDECEC");
                    case RefundType.Discount: return Br("#E8F7F1");
                    default: return Br("#F1EDFF");
                }
            }
        }

    /// <summary>
    /// CHG-v1.1.2-12：金额方向 —— 退款/减免恒为冲减（−）；
    /// 账务调整由「方式」决定：调增补收＋、调减冲正−（未指定方式默认＋）。
    /// </summary>
    public string SignText
    {
        get
        {
            // CHG-v1.1.2-40：减免＝调减应收（不动资金），不再用代表资金流出的「−¥」符号
            if (Dto.RefundType == RefundType.Discount) { return "¥"; }
            if (Dto.RefundType != RefundType.Adjustment) { return "-¥"; }
            return Dto.AdjustDir == 2 ? "-¥" : "+¥";
        }
    }

        public string NoText { get { return string.IsNullOrEmpty(Dto.RefNo) ? "REF-" + Dto.Id.ToString("D4") : Dto.RefNo; } }

        public string AmountText { get { return SignText + Dto.Amount.ToString("N2"); } }

        /// <summary>
        /// CHG-v1.1.2-04：无关联账单的冲正/补收记录（bill_id = 0）明确标注，避免与「数据缺失」混淆。
        /// CHG-v1.5.0-08：连带楼栋 / 单元一起显示（「楼栋/单元/房号」），不必导出 PDF 才能核对。
        /// </summary>
        public string PropertyNoText
        {
            get
            {
                if (Dto.BillId <= 0) { return "无关联账单"; }
                var parts = new System.Collections.Generic.List<string>();
                if (!string.IsNullOrWhiteSpace(Dto.BuildingNo)) { parts.Add(Dto.BuildingNo.Trim()); }
                if (!string.IsNullOrWhiteSpace(Dto.UnitNo))
                {
                    string unit = Dto.UnitNo.Trim();
                    parts.Add(unit.EndsWith("单元", StringComparison.Ordinal) ? unit : unit + "单元");
                }
                if (!string.IsNullOrWhiteSpace(Dto.PropertyNo)) { parts.Add(Dto.PropertyNo.Trim()); }
                return parts.Count == 0 ? "—" : string.Join("/", parts);
            }
        }

        public string Reason { get { return string.IsNullOrEmpty(Dto.Reason) ? "—" : Dto.Reason; } }

        public string DateText { get { return Dto.CreatedAt.ToString("yyyy-MM-dd"); } }

        /// <summary>节点流仅作状态展示（负责人早期决策：不落地审批流）。</summary>
        public string StatusText { get { return "已完成"; } }

        public string NodeText { get { return "已归档"; } }

        /// <summary>CHG-v1.1.2-12：处理方式（落库留痕，记录表展示）。</summary>
        public string MethodText { get { return string.IsNullOrEmpty(Dto.Method) ? "—" : Dto.Method; } }

        public string AttachmentText { get { return string.IsNullOrEmpty(Dto.AttachmentName) ? "—" : Dto.AttachmentName; } }

        private static Brush Br(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }
    }

    /// <summary>关联房产选项（PG-FIN-04）。</summary>
    public class RefundPropertyOption
    {
        /// <summary>v2.3.0：服务端稳定缴费对象键。</summary>
        public string PayerKey { get; set; }

        /// <summary>CHG-v1.1.0-13：关联对象类型 —— 0 房产／1 车位／2 业主直缴（车位与业主直缴账单也需可登记调整）。</summary>
        public int ObjectKind { get; set; }

        public int ObjectId { get; set; }

        /// <summary>
        /// CHG-v1.1.0-18：自定义缴费对象名称（ObjectKind=3 时按名称匹配账单，其余类型为空）。
        /// </summary>
        public string PayerName { get; set; }

        /// <summary>
        /// CHG-v1.2.0-34：缴费人（业主）主键 —— **本轮的关键口径**：关联对象改为按「缴费人」聚合，
        /// 一位业主只出现一条（其名下房产 / 车位 / 业主直缴的全部账单都归到这一条），
        /// 不再因缴费对象不同而重复出现同一业主（负责人反馈的「关联对象有噪音」）。
        /// </summary>
        public int? PayerOwnerId { get; set; }

        /// <summary>缴费人姓名（业主姓名；自定义缴费对象为空）。</summary>
        public string OwnerName { get; set; }

        /// <summary>主房产楼栋 / 单元 / 房号（与收款登记下拉同源：同一套主房产，单元缺失自动省略）。</summary>
        public string BuildingNo { get; set; }
        public string UnitNo { get; set; }
        public string RoomNo { get; set; }

        /// <summary>车库位编号（缴费人名下没有房产或未绑房产时兜底定位）。</summary>
        public string SpaceNo { get; set; }
        public int SpaceCount { get; set; }

        /// <summary>该缴费人名下关联账单笔数（下拉文案「账单 N 笔」）。</summary>
        public int BillCount { get; set; }

        /// <summary>地址段「楼栋/单元/房号」（单元号补「单元」后缀；缺项自动省略）。</summary>
        public string AddressPathText
        {
            get
            {
                var parts = new System.Collections.Generic.List<string>();
                if (!string.IsNullOrWhiteSpace(BuildingNo)) { parts.Add(BuildingNo.Trim()); }
                if (!string.IsNullOrWhiteSpace(UnitNo))
                {
                    string unit = UnitNo.Trim();
                    parts.Add(unit.EndsWith("单元", StringComparison.Ordinal) ? unit : unit + "单元");
                }
                if (!string.IsNullOrWhiteSpace(RoomNo)) { parts.Add(RoomNo.Trim()); }
                return string.Join("/", parts);
            }
        }

        /// <summary>
        /// CHG-v1.2.0-34：下拉展示 —— 与收款登记缴费对象同口径
        /// 「业主姓名 · 楼栋/单元/房号 · 账单 N 笔」；无房产的缴费人用「车位 X / 业主直缴」兜底；
        /// 自定义缴费对象用「名称 · 自定义缴费对象 · 账单 N 笔」；首项为「不指定（全部账单可选）」。
        /// </summary>
        public string DisplayText
        {
            get
            {
                if (ObjectKind < 0) { return "不指定（全部账单可选）"; }
                if (!string.IsNullOrWhiteSpace(PayerName))
                {
                    return PayerName.Trim() + " · 自定义缴费对象 · 账单 " + BillCount + " 笔";
                }
                string name = string.IsNullOrWhiteSpace(OwnerName) ? "（未绑定业主）" : OwnerName.Trim();
                string address = AddressPathText;
                if (!string.IsNullOrEmpty(address))
                {
                    return name + " · " + address + " · 账单 " + BillCount + " 笔";
                }
                string label = string.IsNullOrEmpty(SpaceNo)
                    ? "业主直缴"
                    : "车位 " + SpaceNo + (SpaceCount > 1 ? " 等 " + SpaceCount + " 个" : string.Empty);
                return name + " · " + label + " · 账单 " + BillCount + " 笔";
            }
        }
    }

    /// <summary>
    /// CHG-v1.1.2-40：退款/减免/调整页的账单候选行 —— 在收款登记账单行之上叠加本页的金额口径提示
    /// （退款/调整看「实缴」，减免看「未收余额」），避免两种口径在同一个列表里说不清。
    /// </summary>
    public class RefundBillRow : PaymentBillRow
    {
        private string _pickerMoneyText = string.Empty;

        /// <summary>候选行右侧的金额提示，如「实缴 ¥100.00」「未收 ¥80.00」。</summary>
        public string PickerMoneyText
        {
            get { return _pickerMoneyText; }
            set { SetProperty(ref _pickerMoneyText, value); }
        }

        /// <summary>未收余额＝应收 − 实缴（减免的可登记上限）。</summary>
        public decimal UnreceivedAmount
        {
            get { return Dto == null ? 0m : Dto.Amount - Dto.PaidAmount; }
        }
    }

    /// <summary>退款/减免/调整页（PG-FIN-04，UC-FIN-004，BR-FIN-06/10；T4F-4-1 三页签/关联房产/方式/附件/记录表列）。</summary>
    public class RefundAdjustmentViewModel : FinancePageViewModel
    {
        private static readonly string AttachDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "PropertyManagement", "attachments");

        private RefundPropertyOption _selectedProperty;
        private PaymentBillRow _selectedBill;
        private int _refundType;
        private int _methodIndex;
        private decimal _amount;
        private string _reason = string.Empty;
        private bool _confirmed;
        private string _largeHint = string.Empty;
        private string _attachmentName = string.Empty;
        private string _attachmentPath = string.Empty;
        private string _formTitle = "退款申请";
        private string _amountLabel = "退款金额";

        /// <summary>CHG-v1.2.0-36：页内确认弹窗（提交范围确认 / 删除旧账单确认共用一个弹层）。</summary>
        private bool _isConfirmVisible;
        private string _confirmTitle = string.Empty;
        private string _confirmMessage = string.Empty;
        private string _confirmOkText = "确认";
        /// <summary>待确认动作：0 无 / 1 提交登记 / 2 删除旧账单。</summary>
        private int _pendingAction;
        private System.Collections.Generic.List<int> _pendingBillIds;
        /// <summary>CHG-v1.4.0-01：待确认删除的调整记录（动作 = 3）。</summary>
        private RefundAdjustmentDto _pendingRefundRecord;
        /// <summary>CHG-v1.5.0-01：待确认批量删除的记录主键（动作 = 4）。</summary>
        private System.Collections.Generic.List<int> _pendingRecordIds;
        private const int PickerPageSize = 20;
        private readonly DispatcherTimer _objectSearchDebounce;
        private int _objectPage = 1;
        private int _objectTotal;
        private int _objectSearchSeq;
        private int _billPage = 1;
        private int _billTotal;
        private int _billLoadSeq;
        private int _billScopeSeq;
        private readonly System.Collections.Generic.Dictionary<int, BillListItemDto> _checkedBillDtos
            = new System.Collections.Generic.Dictionary<int, BillListItemDto>();

        public RefundAdjustmentViewModel(IApiClient api) : base(api)
        {
            _objectSearchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _objectSearchDebounce.Tick += async (s, e) =>
            {
                _objectSearchDebounce.Stop();
                await LoadObjectPageAsync(1);
            };
            SubmitCommand = new AsyncRelayCommand(SubmitAsync);
            PickAttachmentCommand = new RelayCommand(PickAttachment);
            // CHG-v1.2.0-36：关联账单「删除旧账单」入口 + 共用的确认弹层命令
            RequestDeleteBillsCommand = new RelayCommand(RequestDeleteBills);
            ConfirmActionCommand = new AsyncRelayCommand(ConfirmActionAsync);
            CancelActionCommand = new RelayCommand(CancelAction);
            // CHG-v1.5.0-01：最近申请记录「批量删除」入口
            BatchDeleteRecordsCommand = new AsyncRelayCommand(RequestBatchDeleteRecordsAsync);
            ObjectPrevPageCommand = new AsyncRelayCommand(() => LoadObjectPageAsync(_objectPage - 1), () => CanObjectPrev);
            ObjectNextPageCommand = new AsyncRelayCommand(() => LoadObjectPageAsync(_objectPage + 1), () => CanObjectNext);
            BillsPrevPageCommand = new AsyncRelayCommand(() => LoadBillPageAsync(_billPage - 1), () => CanBillsPrev);
            BillsNextPageCommand = new AsyncRelayCommand(() => LoadBillPageAsync(_billPage + 1), () => CanBillsNext);
            UpdateMethodOptions();
            _ = LoadAsync();
        }

        public ObservableCollection<RefundPropertyOption> Properties { get; } = new ObservableCollection<RefundPropertyOption>();

        /// <summary>
        /// CHG-v1.4.0-06（负责人 2026-10-08 反馈「关联对象下拉框需要支持搜索对象」）：
        /// 「关联对象」候选的**过滤后视图** —— 输入关键字即时收敛列表；「不指定（全部账单可选）」恒在首位。
        /// </summary>
        public ObservableCollection<RefundPropertyOption> FilteredProperties { get; } = new ObservableCollection<RefundPropertyOption>();

        /// <summary>关联对象下拉浮层是否展开（CHG-v1.4.0-06：改为窗口内浮层 + 搜索框）。</summary>
        public bool IsObjectPickerOpen { get { return _isObjectPickerOpen; } set { SetProperty(ref _isObjectPickerOpen, value); } }
        private bool _isObjectPickerOpen;

        /// <summary>关联对象搜索关键字（输入即过滤候选；点选条目后回填为所选对象文本）。</summary>
        public string ObjectSearchKeyword
        {
            get { return _objectSearchKeyword; }
            set
            {
                if (SetProperty(ref _objectSearchKeyword, value))
                {
                    _objectSearchDebounce.Stop();
                    _objectSearchDebounce.Start();
                }
            }
        }
        private string _objectSearchKeyword = string.Empty;

        /// <summary>关联对象搜索匹配情况（浮层内提示）。</summary>
        public string ObjectMatchText
        {
            get
            {
                return "共 " + _objectTotal + " 个关联对象 · 本页 " +
                       FilteredProperties.Count(x => x.ObjectKind >= 0) + " 条";
            }
        }

        /// <summary>关联对象搜索框引导文字。</summary>
        public string ObjectSearchPlaceholder
        {
            get { return "搜索缴费人 / 楼栋 / 房号（可下拉选择）"; }
        }

        public string ObjectPageText
        {
            get { return "第 " + _objectPage + "/" + LastObjectPage + " 页"; }
        }

        public int LastObjectPage
        {
            get { return _objectTotal <= 0 ? 1 : ((_objectTotal + PickerPageSize - 1) / PickerPageSize); }
        }

        public bool CanObjectPrev { get { return _objectPage > 1; } }
        public bool CanObjectNext { get { return _objectPage < LastObjectPage; } }
        public IAsyncRelayCommand ObjectPrevPageCommand { get; }
        public IAsyncRelayCommand ObjectNextPageCommand { get; }

        /// <summary>当前关联对象展示文本（未选=「不指定」）。</summary>
        public string SelectedObjectText
        {
            get { return _selectedProperty == null ? "不指定（全部账单可选）" : _selectedProperty.DisplayText; }
        }

        public ObservableCollection<RefundBillRow> Bills { get; } = new ObservableCollection<RefundBillRow>();

        public ObservableCollection<RefundBillRow> FilteredBills { get; } = new ObservableCollection<RefundBillRow>();

        public string BillsPageText
        {
            get { return "共 " + _billTotal + " 张 · 第 " + _billPage + "/" + LastBillsPage + " 页"; }
        }

        public int LastBillsPage
        {
            get { return _billTotal <= 0 ? 1 : ((_billTotal + PickerPageSize - 1) / PickerPageSize); }
        }

        public bool CanBillsPrev { get { return _billPage > 1; } }
        public bool CanBillsNext { get { return _billPage < LastBillsPage; } }
        public IAsyncRelayCommand BillsPrevPageCommand { get; }
        public IAsyncRelayCommand BillsNextPageCommand { get; }

        public ObservableCollection<RefundRow> Records { get; } = new ObservableCollection<RefundRow>();

        public ObservableCollection<string> MethodOptions { get; } = new ObservableCollection<string>();

        // ---------- CHG-v1.5.0-01：最近申请记录「勾选 + 全选 + 批量删除」 ----------

        /// <summary>批量删除命令（页面工具栏入口）。</summary>
        public IAsyncRelayCommand BatchDeleteRecordsCommand { get; }

        /// <summary>勾选的记录数文案（记录卡标题右侧）。</summary>
        public string SelectedRecordCountText
        {
            get
            {
                int n = Records.Count(x => x.IsChecked);
                return n == 0 ? "未勾选" : ("已勾选 " + n + " 条");
            }
        }

        /// <summary>全选（作用域 = 当前「最近申请记录」列表）。</summary>
        public bool IsAllRecordsChecked
        {
            get { return Records.Count > 0 && Records.All(x => x.IsChecked); }
            set
            {
                foreach (RefundRow row in Records) { row.IsChecked = value; }
                NotifyRecordSelectionChanged();
            }
        }

        private void OnRecordRowChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(RefundRow.IsChecked))
            {
                NotifyRecordSelectionChanged();
            }
        }

        private void NotifyRecordSelectionChanged()
        {
            OnPropertyChanged(nameof(SelectedRecordCountText));
            OnPropertyChanged(nameof(IsAllRecordsChecked));
        }

        public RefundPropertyOption SelectedProperty
        {
            get { return _selectedProperty; }
            set
            {
                if (SetProperty(ref _selectedProperty, value))
                {
                    OnPropertyChanged(nameof(SelectedObjectText));
                    _checkedBillDtos.Clear();
                    _billScopeSeq++;
                    _ = LoadBillPageAsync(1);
                }
            }
        }

        /// <summary>
        /// v2.3.0：关联对象改为服务端检索 + 每页 20 条。每次仅替换当前页，旧请求根据序号丢弃。
        /// </summary>
        private async Task LoadObjectPageAsync(int pageIndex)
        {
            int target = pageIndex < 1 ? 1 : pageIndex;
            int seq = ++_objectSearchSeq;
            string keyword = (ObjectSearchKeyword ?? string.Empty).Trim();
            if (_selectedProperty != null && keyword.Length > 0 &&
                string.Equals(keyword, _selectedProperty.DisplayText, StringComparison.OrdinalIgnoreCase))
            {
                keyword = string.Empty;
            }
            try
            {
                PageResult<BillPayerOptionDto> page = await Api.QueryBillPayerOptionsAsync(new BillPayerQueryRequest
                {
                    PageIndex = target,
                    PageSize = PickerPageSize,
                    Keyword = keyword,
                    CandidateMode = CurrentCandidateMode(),
                    ExcludeArchived = true
                });
                if (seq != _objectSearchSeq) { return; }

                int last = page.Total <= 0 ? 1 : ((page.Total + PickerPageSize - 1) / PickerPageSize);
                if (target > last)
                {
                    target = last;
                    page = await Api.QueryBillPayerOptionsAsync(new BillPayerQueryRequest
                    {
                        PageIndex = target,
                        PageSize = PickerPageSize,
                        Keyword = keyword,
                        CandidateMode = CurrentCandidateMode(),
                        ExcludeArchived = true
                    });
                    if (seq != _objectSearchSeq) { return; }
                }

                _objectPage = target;
                _objectTotal = page.Total;
                Properties.Clear();
                foreach (BillPayerOptionDto dto in page.Items)
                {
                    Properties.Add(new RefundPropertyOption
                    {
                        PayerKey = dto.PayerKey,
                        ObjectKind = dto.ObjectKind,
                        ObjectId = dto.ObjectId,
                        PayerOwnerId = dto.PayerOwnerId,
                        PayerName = string.IsNullOrWhiteSpace(dto.PayerName) ? null : dto.PayerName.Trim(),
                        OwnerName = dto.OwnerName ?? "",
                        BuildingNo = dto.BuildingNo,
                        UnitNo = dto.UnitNo,
                        RoomNo = dto.RoomNo,
                        SpaceNo = dto.SpaceNo,
                        SpaceCount = dto.SpaceCount,
                        BillCount = dto.BillCount
                    });
                }
                RefundPropertyOption keep = _selectedProperty == null || string.IsNullOrWhiteSpace(_selectedProperty.PayerKey)
                    ? null
                    : Properties.FirstOrDefault(x => string.Equals(x.PayerKey, _selectedProperty.PayerKey, StringComparison.Ordinal));
                if (keep != null) { _selectedProperty = keep; OnPropertyChanged(nameof(SelectedProperty)); }

                FilteredProperties.Clear();
                FilteredProperties.Add(new RefundPropertyOption { ObjectKind = -1 });
                foreach (RefundPropertyOption option in Properties) { FilteredProperties.Add(option); }
                OnPropertyChanged(nameof(ObjectMatchText));
                OnPropertyChanged(nameof(SelectedObjectText));
                RaiseObjectPageState();
            }
            catch (Exception ex)
            {
                if (seq == _objectSearchSeq) { ErrorText = "关联对象加载失败：" + ex.Message; }
            }
        }

        /// <summary>
        /// CHG-v1.4.0-06：点选关联对象 —— 回填搜索框显示所选对象、收起浮层、按所选对象过滤候选账单。
        /// 与「关联账单」浮层同一交互口径（点选后浮层收起，输入框保留所选内容）。
        /// </summary>
        public void SelectObject(RefundPropertyOption option)
        {
            if (option == null) { return; }
            SelectedProperty = option;
            _objectSearchKeyword = option.DisplayText;
            _objectSearchDebounce.Stop();
            OnPropertyChanged(nameof(ObjectSearchKeyword));
            IsObjectPickerOpen = false;
        }

        public PaymentBillRow SelectedBill
        {
            get { return _selectedBill; }
            set
            {
                if (SetProperty(ref _selectedBill, value))
                {
                    // CHG-v1.1.2-24（负责人裁定）：金额只跟随「关联账单勾选」联动 ——
                    // 勾选 1 张 → 自动补全该账单金额；未勾选 → 0；勾选多张 → 保持用户填写的「每张金额」。
                    // 因此这里不再因「行选中」而改写金额（避免未勾选时被预填）。
                }
            }
        }

        // ---------- CHG-v1.1.0-13：关联账单支持多选 + 全选（批量登记同类型调整） ----------

        /// <summary>关联账单选择面板是否展开（下拉浮层）。</summary>
        public bool IsBillPickerOpen { get { return _isBillPickerOpen; } set { SetProperty(ref _isBillPickerOpen, value); } }
        private bool _isBillPickerOpen;

        /// <summary>下拉框显示文本：未选=提示语；已选 1 张=账单摘要；多张=已选 N 张账单。</summary>
        public string BillPickerText
        {
            get
            {
                int count = CheckedBills.Count;
                if (count == 0)
                {
                    // CHG-v1.1.2-04：账务调整允许不选账单（冲正/补收无对应账单的场景）
                    return RefundType == 2 ? "可不选（无账单的冲正/补收）" : "请选择关联账单（可多选/全选）";
                }
                if (count == 1) { return CheckedBills[0].NoText + " · " + CheckedBills[0].Dto.ChargeItemName; }
                return "已选 " + count + " 张账单";
            }
        }

        /// <summary>已勾选账单（跨页保留；以 BillId 为唯一键）。</summary>
        private System.Collections.Generic.List<RefundBillRow> CheckedBills
        {
            get
            {
                return _checkedBillDtos.Values
                    .OrderBy(x => x.DueAt)
                    .ThenBy(x => x.Id)
                    .Select(x => new RefundBillRow { Dto = x })
                    .ToList();
            }
        }

        public int CheckedBillCount { get { return CheckedBills.Count; } }

        /// <summary>
        /// CHG-v1.4.0-07（负责人 2026-10-08 裁定 A）：**「不指定关联对象」时同样允许全选** ——
        /// 全选作用域恒为**当前候选列表**（退款/调整＝有实缴；减免＝有未收余额），
        /// 防错改由「提交前范围确认弹窗」承担（逐条列明本次处理的账单：缴费人 / 期间 / 金额）。
        /// 原 CHG-v1.2.0-36 的做法是「不指定即禁用全选」，负责人本轮反馈需要放开。
        /// </summary>
        public bool CanSelectAllBills
        {
            get { return _billTotal > 0; }
        }

        /// <summary>全选可用性提示（放在「全选」右侧，说明当前全选的作用域）。</summary>
        public string SelectAllHintText
        {
            get
            {
                if (!CanSelectAllBills) { return "当前没有候选账单可全选"; }
                if (_selectedProperty == null || _selectedProperty.ObjectKind < 0)
                {
                    return "全选范围：全部候选账单 " + _billTotal + " 张，跨页累计（提交前需确认）";
                }
                return "全选范围：本关联对象下 " + _billTotal + " 张候选账单，跨页累计";
            }
        }

        /// <summary>全选：作用域＝当前候选列表（退款/调整＝有实缴；减免＝有未收余额）。</summary>
        public bool IsSelectAllBills
        {
            get { return _billTotal > 0 && _checkedBillDtos.Count >= _billTotal; }
            set
            {
                if (value)
                {
                    _ = SelectAllCandidateBillsAsync();
                }
                else
                {
                    _checkedBillDtos.Clear();
                    foreach (RefundBillRow row in FilteredBills) { row.IsChecked = false; }
                    NotifyBillPickerChanged();
                }
            }
        }

        /// <summary>
        /// 勾选汇总提示（每张金额口径，合计 = 每张金额 × 张数）。
        /// CHG-v1.2.0-36：同时列出**账单号**（前 3 张）—— 让用户在提交前看清「这次到底处理了哪几张」。
        /// </summary>
        public string CheckedBillsText
        {
            get
            {
                int count = CheckedBillCount;
                if (count == 0)
                {
                    return RefundType == 2 ? "未勾选账单：本次登记为无账单的冲正/补收" : "未勾选账单";
                }
                string nos = string.Join("、", CheckedBills.Take(3).Select(x => x.NoText));
                if (count > 3) { nos += " 等 " + count + " 张"; }
                return count == 1
                    ? ("已选 1 张 · " + nos)
                    // CHG-v1.2.0-37：多选＝按各自登记上限核销，此处展示**合计**
                    : ("已选 " + count + " 张 · 合计 ¥" + Amount.ToString("N2") + "（按各自登记上限核销）· " + nos);
            }
        }

        /// <summary>是否处于批量登记模式（勾选 ≥2 张）。</summary>
        public bool IsBatchRefund { get { return CheckedBillCount >= 2; } }

        /// <summary>
        /// CHG-v1.2.0-37：金额是否可编辑 —— 多选（≥2 张）时金额自动置为**勾选账单合计**并锁定
        /// （与收款登记「统一收款」同口径：按合计核销、不支持改额）；单张时仍可改额（支持部分退/减）。
        /// </summary>
        public bool IsAmountEditable { get { return !IsBatchRefund; } }

        private void OnBillRowChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(PaymentBillRow.IsChecked)) { return; }
            var row = sender as RefundBillRow;
            if (row != null && row.Dto != null)
            {
                if (row.IsChecked) { _checkedBillDtos[row.Dto.Id] = row.Dto; }
                else { _checkedBillDtos.Remove(row.Dto.Id); }
            }
            NotifyBillPickerChanged();
        }

        private void NotifyBillPickerChanged()
        {
            OnPropertyChanged(nameof(BillPickerText));
            OnPropertyChanged(nameof(CheckedBillCount));
            OnPropertyChanged(nameof(IsSelectAllBills));
            // CHG-v1.2.0-36：全选可用性 / 作用域提示随「关联对象」与候选列表变化
            OnPropertyChanged(nameof(CanSelectAllBills));
            OnPropertyChanged(nameof(SelectAllHintText));
            OnPropertyChanged(nameof(CheckedBillsText));
            OnPropertyChanged(nameof(IsBatchRefund));
            OnPropertyChanged(nameof(AmountLabelFull));
            // CHG-v1.2.0-37：多选时金额锁定为「合计」
            OnPropertyChanged(nameof(IsAmountEditable));
            SyncAmountWithCheckedBills();
        }

        /// <summary>
        /// CHG-v1.1.2-24：金额与「关联账单」联动 —— 未勾选 → 0；勾选 1 张 → 自动补全该账单的
        /// 登记上限；**勾选 ≥2 张 → 自动汇总为「勾选账单合计」**（CHG-v1.2.0-37：负责人反馈
        /// 「勾选全选之后，金额框只显示一条账单的金额、没有统计全选后的总金额」）。
        /// CHG-v1.1.2-40：上限随页签口径 —— 退款/调整＝实缴金额，减免＝未收余额（应收 − 实缴）。
        /// </summary>
        private void SyncAmountWithCheckedBills()
        {
            int count = CheckedBillCount;
            if (count == 0) { Amount = 0m; return; }
            if (count == 1)
            {
                Amount = BillCap(CheckedBills[0]);
                return;
            }
            // 多选 / 全选：合计（每张按其登记上限累加）
            Amount = CheckedBills.Sum(x => BillCap(x));
        }

        /// <summary>单张账单在当前页签口径下的登记上限（退款/调整＝实缴；减免＝未收余额）。</summary>
        private decimal BillCap(RefundBillRow row)
        {
            if (row == null || row.Dto == null) { return 0m; }
            if (_refundType == 1) { return row.UnreceivedAmount; }
            if (_refundType == 2)
            {
                string method = MethodOptions.Count > MethodIndex && MethodIndex >= 0 ? MethodOptions[MethodIndex] : string.Empty;
                bool supplement = (method ?? string.Empty).IndexOf("补收", StringComparison.Ordinal) >= 0 ||
                                  (method ?? string.Empty).IndexOf("调增", StringComparison.Ordinal) >= 0;
                return supplement ? row.UnreceivedAmount : row.Dto.PaidAmount;
            }
            return row.Dto.PaidAmount;
        }

        /// <summary>金额标签（批量时标注为「合计」——CHG-v1.2.0-37）。</summary>
        public string AmountLabelFull
        {
            get { return IsBatchRefund ? (AmountLabel + "（合计）") : AmountLabel; }
        }

        public int RefundType
        {
            get { return _refundType; }
            set
            {
                if (SetProperty(ref _refundType, value))
                {
                    UpdateMethodOptions();
                    switch (value)
                    {
                        // CHG-v1.1.2-10：清除页面可见的 mock 编号（UC-FIN-004 一类开发期痕迹）
                        case 0: FormTitle = "退款申请"; AmountLabel = "退款金额"; break;
                        case 1: FormTitle = "费用减免"; AmountLabel = "减免金额"; break;
                        // CHG-v1.1.2-04：账务调整的金额语义明确为「冲正或补收金额」
                        // CHG-v1.1.2-24：金额统一由「关联账单勾选」联动（下方 NotifyBillPickerChanged →
                        // SyncAmountWithCheckedBills）：未勾选为 0、勾选 1 张补全账单金额
                        default: FormTitle = "账务调整"; AmountLabel = "冲正或补收金额"; break;
                    }
                    RefreshLargeHint();
                    // v2.3.0：页签决定服务端候选口径；切换时清空跨页选择并重新加载第 1 页。
                    _checkedBillDtos.Clear();
                    _billScopeSeq++;
                    RefreshRowMoneyText();
                    _ = LoadObjectPageAsync(1);
                    _ = LoadBillPageAsync(1);
                    OnPropertyChanged(nameof(DirectionHint));
                }
            }
        }

        public int MethodIndex
        {
            get { return _methodIndex; }
            set
            {
                if (SetProperty(ref _methodIndex, value))
                {
                    if (RefundType == 2)
                    {
                        RefreshRowMoneyText();
                        NotifyBillPickerChanged();
                    }
                    OnPropertyChanged(nameof(DirectionHint));
                }
            }
        }

        /// <summary>
        /// CHG-v1.1.2-12：方向提示 —— 账务调整的 +/− 由「方式」决定（调增补收＝＋计入应收、调减冲正＝−冲减）。
        /// CHG-v1.1.2-40：补齐退款/减免两条链路的落账口径说明（退款冲减实缴、减免调减应收）。
        /// </summary>
        public string DirectionHint
        {
            get
            {
                if (RefundType == 0)
                {
                    return "本次按「冲减实缴」登记：从已收金额中退还业主，账单应收金额不变";
                }
                if (RefundType == 1)
                {
                    return "本次按「调减应收」登记：直接减少账单应收金额（已缴金额不变，不产生资金流出）";
                }
                string method = MethodOptions.Count > MethodIndex && MethodIndex >= 0 ? MethodOptions[MethodIndex] : string.Empty;
                if (method == null) { method = string.Empty; }
                if (method.IndexOf("补收", StringComparison.Ordinal) >= 0 || method.IndexOf("调增", StringComparison.Ordinal) >= 0)
                {
                    return "本次按「＋」登记：调增补收，计入应收金额（可无关联账单/对象）";
                }
                if (method.IndexOf("冲正", StringComparison.Ordinal) >= 0 || method.IndexOf("调减", StringComparison.Ordinal) >= 0)
                {
                    return "本次按「−」登记：调减冲正，冲减应收金额（可无关联账单/对象）";
                }
                return "请选择方式以确定登记方向：调增补收（＋）/ 调减冲正（−）";
            }
        }

        public decimal Amount
        {
            get { return _amount; }
            set
            {
                if (SetProperty(ref _amount, value))
                {
                    RefreshLargeHint();
                    OnPropertyChanged(nameof(CheckedBillsText));
                }
            }
        }

        public string Reason { get { return _reason; } set { SetProperty(ref _reason, value); } }

        public bool Confirmed { get { return _confirmed; } set { SetProperty(ref _confirmed, value); } }

        public string LargeHint { get { return _largeHint; } private set { SetProperty(ref _largeHint, value); } }

        public bool HasLargeHint { get { return !string.IsNullOrEmpty(_largeHint); } }

        public string FormTitle { get { return _formTitle; } private set { SetProperty(ref _formTitle, value); } }

        public string AmountLabel { get { return _amountLabel; } private set { SetProperty(ref _amountLabel, value); } }

        public string AttachmentName { get { return _attachmentName; } private set { SetProperty(ref _attachmentName, value); } }
        public string AttachmentPath { get { return _attachmentPath; } private set { SetProperty(ref _attachmentPath, value); } }

        public bool HasAttachment { get { return !string.IsNullOrEmpty(_attachmentName); } }

        public IAsyncRelayCommand SubmitCommand { get; }

        public IRelayCommand PickAttachmentCommand { get; }

        /// <summary>CHG-v1.2.0-36：删除所选旧账单（仅已结清；未缴费账单不可删除）。</summary>
        public IRelayCommand RequestDeleteBillsCommand { get; }

        /// <summary>CHG-v1.2.0-36：确认弹层「确认」——按待确认动作分发（提交登记 / 删除旧账单）。</summary>
        public IAsyncRelayCommand ConfirmActionCommand { get; }

        /// <summary>CHG-v1.2.0-36：确认弹层「取消」。</summary>
        public IRelayCommand CancelActionCommand { get; }

        public bool IsConfirmVisible
        {
            get { return _isConfirmVisible; }
            private set { SetProperty(ref _isConfirmVisible, value); }
        }

        public string ConfirmTitle
        {
            get { return _confirmTitle; }
            private set { SetProperty(ref _confirmTitle, value); }
        }

        public string ConfirmMessage
        {
            get { return _confirmMessage; }
            private set { SetProperty(ref _confirmMessage, value); }
        }

        public string ConfirmOkText
        {
            get { return _confirmOkText; }
            private set { SetProperty(ref _confirmOkText, value); }
        }

        public async Task LoadAsync()
        {
            await RunAsync(async () =>
            {
                _checkedBillDtos.Clear();
                _billScopeSeq++;
                SelectedProperty = null;
                await LoadObjectPageAsync(1);
                await LoadBillPageAsync(1);
                RefreshLargeHint();

                foreach (RefundRow row in Records) { row.PropertyChanged -= OnRecordRowChanged; }
                Records.Clear();
                var rec = await Api.QueryRefundsAsync(new PageRequest { PageIndex = 1, PageSize = 20 });
                foreach (var dto in rec.Items)
                {
                    // CHG-v1.1.2-41：每行绑定「导出PDF」命令（按单据主键导出，服务端回查金额与账单口径）
                    var row = new RefundRow
                    {
                        Dto = dto,
                        ExportCommand = new AsyncRelayCommand(() => ExportRecordPdfAsync(dto)),
                        // CHG-v1.5.0-01：全部记录可删除（软删留痕；调整同步回退账单实缴）
                        DeleteCommand = new AsyncRelayCommand(() => RequestDeleteRecordAsync(dto))
                    };
                    row.PropertyChanged += OnRecordRowChanged;
                    Records.Add(row);
                }
                NotifyRecordSelectionChanged();
            }, "退款记录已加载");
        }

        /// <summary>v2.3.0：关联账单服务端分页，每页 20 条。</summary>
        private async Task LoadBillPageAsync(int pageIndex)
        {
            int seq = ++_billLoadSeq;
            int target = pageIndex < 1 ? 1 : pageIndex;
            try
            {
                PageResult<BillListItemDto> page = await Api.QueryBillsAsync(BuildBillQuery(target, PickerPageSize));
                if (seq != _billLoadSeq) { return; }
                int last = page.Total <= 0 ? 1 : ((page.Total + PickerPageSize - 1) / PickerPageSize);
                if (target > last)
                {
                    target = last;
                    page = await Api.QueryBillsAsync(BuildBillQuery(target, PickerPageSize));
                    if (seq != _billLoadSeq) { return; }
                }

                _billPage = target;
                _billTotal = page.Total;
                foreach (RefundBillRow row in FilteredBills) { row.PropertyChanged -= OnBillRowChanged; }
                FilteredBills.Clear();
                Bills.Clear();
                foreach (BillListItemDto dto in page.Items.GroupBy(x => x.Id).Select(g => g.First())
                    .OrderBy(x => x.DueAt).ThenBy(x => x.Id))
                {
                    var row = new RefundBillRow
                    {
                        Dto = dto
                    };
                    row.IsChecked = _checkedBillDtos.ContainsKey(dto.Id);
                    row.PropertyChanged += OnBillRowChanged;
                    FilteredBills.Add(row);
                    Bills.Add(row);
                }
                SelectedBill = FilteredBills.FirstOrDefault();
                RefreshRowMoneyText();
                NotifyBillPickerChanged();
                RaiseBillPageState();
            }
            catch (Exception ex)
            {
                if (seq == _billLoadSeq) { ErrorText = "关联账单加载失败：" + ex.Message; }
            }
        }

        private BillQueryRequest BuildBillQuery(int pageIndex, int pageSize)
        {
            RefundPropertyOption option = _selectedProperty;
            bool hasObject = option != null && option.ObjectKind >= 0;
            return new BillQueryRequest
            {
                PayerOwnerId = hasObject ? option.PayerOwnerId : null,
                PayerName = hasObject ? option.PayerName : null,
                OwnerId = hasObject && !option.PayerOwnerId.HasValue && string.IsNullOrEmpty(option.PayerName) &&
                          option.ObjectKind == 2 ? (int?)option.ObjectId : null,
                PropertyId = hasObject && !option.PayerOwnerId.HasValue && string.IsNullOrEmpty(option.PayerName) &&
                             option.ObjectKind != 2 ? (int?)option.ObjectId : null,
                CandidateMode = CurrentCandidateMode(),
                ExcludeArchived = true,
                PageIndex = pageIndex,
                PageSize = pageSize
            };
        }

        private BillCandidateMode CurrentCandidateMode()
        {
            if (_refundType == 0) { return BillCandidateMode.Refundable; }
            if (_refundType == 1) { return BillCandidateMode.Reducible; }
            return BillCandidateMode.AllPublished;
        }

        private async Task SelectAllCandidateBillsAsync()
        {
            int scope = _billScopeSeq;
            int seq = ++_billLoadSeq;
            var all = new System.Collections.Generic.Dictionary<int, BillListItemDto>();
            int pageIndex = 1;
            int total = 0;
            try
            {
                do
                {
                    PageResult<BillListItemDto> page = await Api.QueryBillsAsync(BuildBillQuery(pageIndex, 200));
                    if (scope != _billScopeSeq || seq != _billLoadSeq) { return; }
                    total = page.Total;
                    foreach (BillListItemDto dto in page.Items) { all[dto.Id] = dto; }
                    pageIndex++;
                }
                while ((pageIndex - 1) * 200 < total);

                _checkedBillDtos.Clear();
                foreach (var pair in all) { _checkedBillDtos[pair.Key] = pair.Value; }
                foreach (RefundBillRow row in FilteredBills)
                {
                    if (row.Dto != null) { row.IsChecked = _checkedBillDtos.ContainsKey(row.Dto.Id); }
                }
                NotifyBillPickerChanged();
            }
            catch (Exception ex)
            {
                ErrorText = "全选候选账单失败：" + ex.Message;
            }
        }

        private void RaiseObjectPageState()
        {
            OnPropertyChanged(nameof(ObjectPageText));
            OnPropertyChanged(nameof(LastObjectPage));
            OnPropertyChanged(nameof(CanObjectPrev));
            OnPropertyChanged(nameof(CanObjectNext));
            ObjectPrevPageCommand.NotifyCanExecuteChanged();
            ObjectNextPageCommand.NotifyCanExecuteChanged();
        }

        private void RaiseBillPageState()
        {
            OnPropertyChanged(nameof(BillsPageText));
            OnPropertyChanged(nameof(LastBillsPage));
            OnPropertyChanged(nameof(CanBillsPrev));
            OnPropertyChanged(nameof(CanBillsNext));
            BillsPrevPageCommand.NotifyCanExecuteChanged();
            BillsNextPageCommand.NotifyCanExecuteChanged();
        }

        /// <summary>
        /// CHG-v1.1.2-40：行内金额提示同步当前页签口径（退款/调整＝实缴；减免＝未收余额）。
        /// </summary>
        private void RefreshRowMoneyText()
        {
            foreach (RefundBillRow row in FilteredBills)
            {
                if (row.Dto == null) { continue; }
                string method = MethodOptions.Count > MethodIndex && MethodIndex >= 0 ? MethodOptions[MethodIndex] : string.Empty;
                bool supplement = _refundType == 2 &&
                                  ((method ?? string.Empty).IndexOf("补收", StringComparison.Ordinal) >= 0 ||
                                   (method ?? string.Empty).IndexOf("调增", StringComparison.Ordinal) >= 0);
                row.PickerMoneyText = (_refundType == 1 || supplement)
                    ? "未收 ¥" + row.UnreceivedAmount.ToString("N2")
                    : "实缴 ¥" + row.Dto.PaidAmount.ToString("N2");
            }
        }

        private void UpdateMethodOptions()
        {
            MethodOptions.Clear();
            switch (_refundType)
            {
                case 0:
                    MethodOptions.Add("原路退回（3-5 个工作日）");
                    MethodOptions.Add("现金");
                    MethodOptions.Add("转账");
                    break;
                case 1:
                    // CHG-v1.1.2-40：减免＝直接调减账单应收，方式收敛为唯一口径（原「冲减当期账单/自动抵扣下期」
                    // 是「减免当退款用」时代的措辞，会让人误以为动的是已收金额）
                    MethodOptions.Add("直接调减账单应收");
                    break;
                default:
                    MethodOptions.Add("调增补收");
                    MethodOptions.Add("调减冲正");
                    break;
            }
            // CHG-v1.1.2-22：切换页签时 MethodOptions 会被 Clear，ComboBox 借此把 SelectedIndex 写回 -1，
            // 于是重新填充后下拉框空白、方向无从确定 —— 这里把 -1 一并归位到第 1 项（调增补收）
            if (MethodIndex < 0 || MethodIndex >= MethodOptions.Count) { MethodIndex = 0; }
            OnPropertyChanged(nameof(DirectionHint));
        }

        public void RefreshLargeHint()
        {
            LargeHint = Amount > 1000m
                // CHG-v1.1.2-45：提示收敛为一行 —— 大额提示展开时也要给下方记录表留出 2 行位置
                ? "大额登记：金额 > ¥1,000，需勾选负责人确认"
                : string.Empty;
            OnPropertyChanged(nameof(HasLargeHint));
        }

        private void PickAttachment()
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择附件（≤5MB）",
                Filter = "图片/文档|*.jpg;*.jpeg;*.png;*.pdf;*.doc;*.docx;*.xlsx;*.zip|所有文件|*.*"
            };
            if (dialog.ShowDialog() != true) { return; }
            var info = new FileInfo(dialog.FileName);
            if (info.Length > 5 * 1024 * 1024)
            {
                ErrorText = "附件不能超过 5MB";
                return;
            }
            try
            {
                Directory.CreateDirectory(AttachDir);
                string ext = Path.GetExtension(dialog.FileName);
                string storedName = "refund-" + DateTime.Now.ToString("yyyyMMddHHmmssfff") + ext;
                string dest = Path.Combine(AttachDir, storedName);
                File.Copy(dialog.FileName, dest, true);
                AttachmentName = Path.GetFileName(dialog.FileName);
                AttachmentPath = dest;
                OnPropertyChanged(nameof(HasAttachment));
                ErrorText = string.Empty;
            }
            catch (Exception ex)
            {
                ErrorText = "附件保存失败：" + ex.Message;
            }
        }

        private async Task SubmitAsync()
        {
            var checkedBills = CheckedBills;
            // CHG-v1.1.2-04（负责人裁定 A）：账务调整不选账单也允许提交（冲正/补收）；
            // 退款与减免仍需关联账单（要冲减某张账单的实缴金额）。
            if (checkedBills.Count == 0 && RefundType != 2)
            {
                ErrorText = "请勾选关联账单（可多选/全选）";
                return;
            }
            if (Amount <= 0)
            {
                ErrorText = "金额必须大于 0";
                return;
            }
            // CHG-v1.1.2-40：减免只冲减「尚未收到」的应收，超出未收余额先在本页给出可读提示
            if (RefundType == 1)
            {
                RefundBillRow over = checkedBills.Where(x => Amount > x.UnreceivedAmount).FirstOrDefault();
                if (over != null)
                {
                    ErrorText = over.NoText + " 未收余额仅 ¥" + over.UnreceivedAmount.ToString("N2") +
                                "，减免金额超出（减免只调减未收部分）";
                    return;
                }
            }
            if (string.IsNullOrWhiteSpace(Reason))
            {
                ErrorText = "原因必填";
                return;
            }
            // CHG-v1.1.0-14：附件改为可选项（原先必传），不再阻断提交
            if (Amount > 1000m && !Confirmed)
            {
                ErrorText = "大额退款/调整需勾选负责人确认";
                return;
            }

            bool batchMode = checkedBills.Count >= 2;
            // CHG-v1.2.0-35：提交结果提示改为在 RunAsync 之后回写 —— RunAsync 收尾会把 StatusText 复位，
            // 原先在动作内赋值等于「提交成功后状态栏没有回执」（看不到申请编号，也看不到归档解锁说明）。
            // CHG-v1.2.0-36：**多选 / 全选提交前先给范围确认** —— 把「本次处理了哪几张账单」摆到用户眼前，
            // 避免误把无关账单一起登记（负责人反馈「收款登记应缴明细多出几条」的根因即误选范围过大）。
            if (batchMode && _pendingAction != 1)
            {
                _pendingAction = 1;
                ConfirmTitle = "确认" + RefundTypeLabel((RefundType)RefundType);
                ConfirmOkText = "确认提交";
                ConfirmMessage =
                    "本次将对 " + checkedBills.Count + " 张账单登记，合计 ¥" +
                    checkedBills.Sum(x => BillCap(x)).ToString("N2") + "（每张按其登记上限核销）：\n" +
                    string.Join("、", checkedBills.Take(6)
                        .Select(x => x.NoText + " ¥" + BillCap(x).ToString("N2"))) +
                    (checkedBills.Count > 6 ? " 等 " + checkedBills.Count + " 张" : string.Empty) +
                    "\n\n确认后：这些账单会按本次金额冲减；未勾选的账单不受影响。" +
                    (RefundType == 0 ? "退款后若该账单仍有未收金额，会回到收款登记应缴明细。" : string.Empty);
                IsConfirmVisible = true;
                return;
            }
            _pendingAction = 0;
            await ExecuteSubmitAsync(checkedBills);
        }

        /// <summary>
        /// CHG-v1.2.0-36：真正提交（抽出来供「多选范围确认」二次进入）。
        /// 口径：只提交用户勾选的账单（服务端按 BillIds / BillId 逐张处理，不涉及未勾选账单）。
        /// </summary>
        private async Task ExecuteSubmitAsync(System.Collections.Generic.List<RefundBillRow> checkedBills)
        {
            bool batchMode = checkedBills.Count >= 2;
            string submitMessage = string.Empty;
            await RunAsync(async () =>
            {
                var request = new RefundAdjustmentRequest
                {
                    // 无账单的账务调整：BillId 传 0（服务端按「无关联账单」落库）
                    BillId = checkedBills.Count > 0 ? checkedBills[0].Dto.Id : 0,
                    BillIds = checkedBills.Select(x => x.Dto.Id).ToList(),
                    RefundType = (RefundType)RefundType,
                    Amount = Amount,
                    Reason = Reason.Trim(),
                    // CHG-v1.1.2-12：处理方式落库（账务调整的 +/− 由方式决定）
                    Method = MethodOptions.Count > MethodIndex && MethodIndex >= 0 ? MethodOptions[MethodIndex] : null,
                    ConfirmedByManager = Confirmed,
                    AttachmentName = AttachmentName,
                    AttachmentPath = AttachmentPath
                };
                if (batchMode)
                {
                    // CHG-v1.2.0-37：批量按**逐张金额**下发 —— 每张按其登记上限核销（退款/调整＝实缴；
                    // 减免＝未收余额），金额框展示的即这些金额的**合计**；各保留账单号与申请编号。
                    request.Items = checkedBills
                        .Select(x => new RefundBatchItemRequest { BillId = x.Dto.Id, Amount = BillCap(x) })
                        .ToList();
                    request.Amount = request.Items.Sum(x => x.Amount);
                    RefundBatchResultDto batch = await Api.CreateRefundBatchAsync(request);
                    submitMessage = DateTime.Now.ToString("HH:mm:ss ") + "已批量提交：" + batch.Count + " 张账单，合计 ¥" +
                        batch.TotalAmount.ToString("N2") +
                        "（逐张按各自登记上限核销；各账单号保持引用；记录表 → 导出PDF 可留档追溯）" +
                        // CHG-v1.2.0-35：让用户知道归档记录已解锁、账单重新可收
                        (batch.ArchiveReleasedCount > 0
                            ? "；其中 " + batch.ArchiveReleasedCount + " 张原「已结清归档」账单已解除归档 → 重新计入收款登记应缴明细"
                            : string.Empty);
                }
                else
                {
                    RefundAdjustmentDto dto = await Api.CreateRefundAsync(request);
                    submitMessage = DateTime.Now.ToString("HH:mm:ss ") + "已提交：" + dto.RefNo +
                        (checkedBills.Count == 0 ? "（无关联账单的冲正/补收，已单独留痕）" : "（已落账留痕）") +
                        "；记录表 → 导出PDF 可留档追溯" +
                        // CHG-v1.2.0-35：归档账单被退款后重新欠费 → 已自动解锁归档，回到应缴明细
                        (dto.ArchiveReleased
                            ? "；该账单原「已结清归档」已解除 → 重新计入收款登记应缴明细"
                            : string.Empty);
                }
                await LoadAsync();
            }, null);

            if (!string.IsNullOrEmpty(submitMessage)) { StatusText = submitMessage; }
        }

        /// <summary>
        /// CHG-v1.2.0-36：删除「关联账单」里勾选的**旧账单**（已结清记录）——归档语义：
        /// 只从本列表移除，账单与收款、退款、财务报表、收支明细流水、业主档案缴费概况**数据不变**；
        /// **未缴费（未结清）账单不可删除**；删除后重新加载 → 「关联对象」的账单笔数同步更新。
        /// </summary>
        private void RequestDeleteBills()
        {
            var checkedRows = CheckedBills;
            if (checkedRows.Count == 0)
            {
                ErrorText = "请先勾选要删除的旧账单（只删除已结清账单；未缴费账单不可删除）";
                return;
            }
            var deletable = checkedRows.Where(x => x.Dto != null && x.Dto.PaidAmount >= x.Dto.Amount).ToList();
            var blocked = checkedRows.Where(x => x.Dto != null && x.Dto.PaidAmount < x.Dto.Amount).ToList();
            if (deletable.Count == 0)
            {
                ErrorText = "所选 " + checkedRows.Count + " 张账单均未结清（仍有未收金额，未缴费账单不能删除）；" +
                            "请改为勾选已结清的旧账单";
                return;
            }

            _pendingAction = 2;
            _pendingBillIds = deletable.Select(x => x.Dto.Id).ToList();
            ConfirmTitle = "删除旧账单";
            ConfirmOkText = "确认删除";
            ConfirmMessage =
                "将从「关联账单」列表移除 " + deletable.Count + " 条已结清旧账单：" +
                string.Join("、", deletable.Take(6).Select(x => x.NoText)) +
                (deletable.Count > 6 ? " 等 " + deletable.Count + " 张" : string.Empty) +
                "\n\n说明：只从本列表移除，账单与收款、退款、财务报表、收支明细流水、业主档案缴费概况均保留；" +
                "「关联对象」的账单笔数会同步更新。" +
                (blocked.Count > 0 ? "\n未结清的 " + blocked.Count + " 张账单不会被删除。" : string.Empty);
            ErrorText = string.Empty;
            IsConfirmVisible = true;
        }

        /// <summary>CHG-v1.2.0-36：确认弹层「确认」——按待确认动作分发。</summary>
        private async Task ConfirmActionAsync()
        {
            int action = _pendingAction;
            var ids = _pendingBillIds;
            RefundAdjustmentDto pendingRecord = _pendingRefundRecord;
            var pendingRecordIds = _pendingRecordIds;
            IsConfirmVisible = false;
            _pendingAction = 0;
            _pendingBillIds = null;
            _pendingRefundRecord = null;
            _pendingRecordIds = null;

            if (action == 1)
            {
                await ExecuteSubmitAsync(CheckedBills);
                return;
            }
            if (action == 3)
            {
                await ExecuteDeleteRecordAsync(pendingRecord);
                return;
            }
            if (action == 4)
            {
                await ExecuteDeleteRecordsAsync(pendingRecordIds);
                return;
            }
            if (action != 2 || ids == null || ids.Count == 0) { return; }

            string deleteMessage = string.Empty;
            await RunAsync(async () =>
            {
                BillArchiveResultDto result = await Api.ArchiveSettledBillsAsync(
                    new SettledBillArchiveRequest { BillIds = ids });
                // 重新加载候选与「关联对象」笔数（删除后笔数同步更新）
                await LoadAsync();
                deleteMessage = result == null || string.IsNullOrWhiteSpace(result.Message)
                    ? ("已删除 " + ids.Count + " 条旧账单（仅从本列表移除，账务记录保留）")
                    : result.Message;
                if (result != null && result.SkippedCount > 0 && result.SkippedItems != null)
                {
                    deleteMessage += "；未删除：" + string.Join("；", result.SkippedItems);
                }
            }, null);

            if (!string.IsNullOrEmpty(deleteMessage))
            {
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + deleteMessage;
            }
        }

        /// <summary>CHG-v1.2.0-36：确认弹层「取消」。</summary>
        private void CancelAction()
        {
            IsConfirmVisible = false;
            _pendingAction = 0;
            _pendingBillIds = null;
            _pendingRefundRecord = null;
            _pendingRecordIds = null;
        }

        /// <summary>
        /// CHG-v1.4.0-01 初版；CHG-v1.5.0-01（负责人 2026-10-11 裁定）放开为**全部记录可删**。
        /// 走「确认弹层」按记录类型说明影响：调整 → 报表/流水移除金额并回退账单实缴；
        /// 退款 / 减免 → 仅移除记录、账面金额不变。确认后调服务端删除。
        /// </summary>
        private Task RequestDeleteRecordAsync(RefundAdjustmentDto dto)
        {
            if (dto == null || dto.Id <= 0)
            {
                ErrorText = "请选择要删除的记录";
                return Task.CompletedTask;
            }

            _pendingAction = 3;
            _pendingRefundRecord = dto;
            ConfirmTitle = "删除记录";
            ConfirmOkText = "确认删除";
            ConfirmMessage = "将删除" + DescribeRecord(dto) + "\n\n说明：" + DescribeDeleteImpact(dto.RefundType);
            ErrorText = string.Empty;
            IsConfirmVisible = true;
            return Task.CompletedTask;
        }

        /// <summary>CHG-v1.5.0-01：请求批量删除勾选的记录（勾选 / 全选后一次删除）。</summary>
        private Task RequestBatchDeleteRecordsAsync()
        {
            var checkedRows = Records.Where(x => x.IsChecked && x.Dto != null && x.Dto.Id > 0).ToList();
            if (checkedRows.Count == 0)
            {
                ErrorText = "请先勾选要删除的记录（支持全选）";
                return Task.CompletedTask;
            }

            int adjustments = checkedRows.Count(x => x.Dto.RefundType == RefundTypeEnum.Adjustment && x.Dto.BillId > 0);
            int refunds = checkedRows.Count(x => x.Dto.RefundType == RefundTypeEnum.Refund);
            int discounts = checkedRows.Count(x => x.Dto.RefundType == RefundTypeEnum.Discount);
            var parts = new System.Collections.Generic.List<string>();
            if (adjustments > 0) { parts.Add("调整 " + adjustments + " 条（报表/流水移除金额并回退账单实缴）"); }
            if (refunds > 0) { parts.Add("退款 " + refunds + " 条（仅删记录，金额不变）"); }
            if (discounts > 0) { parts.Add("减免 " + discounts + " 条（仅删记录，金额不变）"); }

            _pendingAction = 4;
            _pendingRecordIds = checkedRows.Select(x => x.Dto.Id).ToList();
            ConfirmTitle = "批量删除记录";
            ConfirmOkText = "确认删除";
            ConfirmMessage =
                "将删除 " + checkedRows.Count + " 条记录：" + string.Join("；", parts) + "。\n\n" +
                "说明：删除 = 软删留痕，留痕记录可由「系统设置 → 备份与恢复 → 一键清理残余数据」物理回收。";
            ErrorText = string.Empty;
            IsConfirmVisible = true;
            return Task.CompletedTask;
        }

        /// <summary>记录行摘要（确认弹层用）。</summary>
        private static string DescribeRecord(RefundAdjustmentDto dto)
        {
            string noText = string.IsNullOrEmpty(dto.RefNo) ? "REF-" + dto.Id.ToString("D4") : dto.RefNo;
            string typeText = dto.RefundType == RefundTypeEnum.Refund ? "退款"
                : (dto.RefundType == RefundTypeEnum.Discount ? "减免" : "调整");
            string sign;
            switch (dto.RefundType)
            {
                case RefundTypeEnum.Discount: sign = "¥"; break;
                case RefundTypeEnum.Refund: sign = "-¥"; break;
                default: sign = dto.AdjustDir == 2 ? "-¥" : "+¥"; break;
            }
            return " " + typeText + "记录 " + noText + "　" + sign + dto.Amount.ToString("N2") +
                   " 元　原因：" + (string.IsNullOrWhiteSpace(dto.Reason) ? "—" : dto.Reason.Trim());
        }

        /// <summary>删除影响说明（按记录类型）。</summary>
        private static string DescribeDeleteImpact(RefundTypeEnum type)
        {
            switch (type)
            {
                case RefundTypeEnum.Adjustment:
                    return "财务报表与收支明细流水同步移除该金额，并回退关联账单的实缴；软删留痕，可由一键清理回收。";
                case RefundTypeEnum.Refund:
                    return "仅从「最近申请记录」列表移除，财务报表与收支明细流水的金额数字不受影响；软删留痕，可由一键清理回收。";
                default:
                    return "仅从「最近申请记录」列表移除，账面金额不受影响；软删留痕，可由一键清理回收。";
            }
        }

        /// <summary>CHG-v1.4.0-01 / v1.5.0-01：确认后执行单条删除（服务端软删 + 按类型影响下游）。</summary>
        private async Task ExecuteDeleteRecordAsync(RefundAdjustmentDto dto)
        {
            if (dto == null || dto.Id <= 0) { return; }
            string message = string.Empty;
            await RunAsync(async () =>
            {
                RefundAdjustmentDto deleted = await Api.DeleteRefundAsync(new RefundDeleteRequest { Id = dto.Id });
                await LoadAsync();
                string noText = deleted == null || string.IsNullOrEmpty(deleted.RefNo)
                    ? "REF-" + dto.Id.ToString("D4")
                    : deleted.RefNo;
                message = "已删除记录 " + noText;
            }, null);
            if (!string.IsNullOrEmpty(message))
            {
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + message;
            }
        }

        /// <summary>CHG-v1.5.0-01：确认后执行批量删除（服务端软删 + 按类型影响下游）。</summary>
        private async Task ExecuteDeleteRecordsAsync(System.Collections.Generic.List<int> ids)
        {
            if (ids == null || ids.Count == 0) { return; }
            string message = string.Empty;
            await RunAsync(async () =>
            {
                RefundBatchDeleteResultDto result = await Api.DeleteRefundBatchAsync(
                    new RefundDeleteBatchRequest { Ids = new System.Collections.Generic.List<int>(ids) });
                await LoadAsync();
                int deleted = result == null ? 0 : result.Deleted;
                int skipped = result == null ? 0 : result.Skipped;
                message = "已删除 " + deleted + " 条记录";
                if (result != null && result.BillReverted > 0)
                {
                    message += "（含调整记录：回退账单实缴 " + result.BillReverted + " 张）";
                }
                if (skipped > 0)
                {
                    message += "；跳过 " + skipped + " 条" +
                        (result != null && result.SkippedItems != null && result.SkippedItems.Count > 0
                            ? "：" + string.Join("；", result.SkippedItems) : string.Empty);
                }
            }, null);
            if (!string.IsNullOrEmpty(message))
            {
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + message;
            }
        }

        /// <summary>
        /// CHG-v1.1.2-41：导出单据 PDF（提交后留档 / 审计追溯）。
        /// 口径：只传单据主键 —— 金额、账单口径（应收/实缴/未收/状态）、缴费对象、经办人由服务端回查，
        /// 保证 PDF 与库内记录一致；用户可另存到任意文件夹。
        /// </summary>
        private async Task ExportRecordPdfAsync(RefundAdjustmentDto dto)
        {
            if (dto == null || dto.Id <= 0)
            {
                ErrorText = "请选择要导出的单据";
                return;
            }

            string typeText = RefundTypeLabel(dto.RefundType);
            string refNo = string.IsNullOrEmpty(dto.RefNo) ? "REF-" + dto.Id.ToString("D4") : dto.RefNo;
            string savedPath = null;
            await RunAsync(async () =>
            {
                ReportLogDto log = await Api.ExportRefundRecordAsync(new RefundRecordExportRequest { RefundId = dto.Id });
                if (log == null || log.Id <= 0)
                {
                    throw new InvalidOperationException("单据导出失败：服务端未生成导出记录");
                }
                var dialog = new SaveFileDialog
                {
                    Title = "导出" + typeText + "单据（PDF）",
                    Filter = "PDF 文件|*.pdf",
                    FileName = "安怡物业-" + typeText + "-" + refNo + ".pdf"
                };
                if (dialog.ShowDialog() != true) { return; }
                await Api.DownloadReportFileAsync(log.Id, dialog.FileName);
                savedPath = dialog.FileName;
            }, null);

            if (!string.IsNullOrEmpty(savedPath))
            {
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + typeText + "单据已导出：" + savedPath;
            }
        }

        /// <summary>单据类型中文名（与导出 PDF 的标题口径一致）。</summary>
        private static string RefundTypeLabel(RefundType type)
        {
            switch (type)
            {
                // 注意：本类有同名实例属性 RefundType，此处须用全限定名，否则被解析成属性
                case PropertyManagement.Contract.Enums.RefundType.Refund: return "退款申请";
                case PropertyManagement.Contract.Enums.RefundType.Discount: return "费用减免";
                default: return "财务调整";
            }
        }
    }
}
