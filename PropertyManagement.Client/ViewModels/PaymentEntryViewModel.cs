using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PropertyManagement.Client.Services;
using PropertyManagement.Contract.Auth;
using PropertyManagement.Contract.Common;
using PropertyManagement.Contract.Enums;
using PropertyManagement.Contract.Finance;

namespace PropertyManagement.Client.ViewModels
{
    /// <summary>收款登记行（PG-FIN-03 应缴明细，7 列 + 状态标签）。</summary>
    public class PaymentBillRow : ObservableObject
    {
        private bool _isChecked;
        public BillListItemDto Dto { get; set; }

        /// <summary>CHG-v1.1.0-12：批量选择标记（支持单选/多选/全选统一收款）。</summary>
        public bool IsChecked { get { return _isChecked; } set { SetProperty(ref _isChecked, value); } }

        public string NoText { get { return "BILL-" + Dto.Id.ToString("D4"); } }

        /// <summary>
        /// CHG-v1.1.0-24：账单期间紧凑显示（同年省略结束年份、去空格）——
        /// 应缴明细「账单期间」列宽有限（含 12px 单元格内边距），原始 `YYYY-MM-DD ~ YYYY-MM-DD` 会被裁切。
        /// </summary>
        public string CyclePeriodText
        {
            get
            {
                string raw = Dto == null || string.IsNullOrWhiteSpace(Dto.CyclePeriod) ? "—" : Dto.CyclePeriod.Trim();
                if (raw == "—") { return raw; }
                string compact = raw.Replace(" ", string.Empty);
                string[] parts = compact.Split('~');
                if (parts.Length == 2 && parts[0].Length >= 10 && parts[1].Length >= 10 &&
                    parts[0].Substring(0, 4) == parts[1].Substring(0, 4))
                {
                    return parts[0] + "~" + parts[1].Substring(5);
                }
                return compact;
            }
        }

        /// <summary>CHG-v1.1.0-24：完整账单期间（悬停提示）。</summary>
        public string CyclePeriodFull
        {
            get { return Dto == null || string.IsNullOrWhiteSpace(Dto.CyclePeriod) ? "—" : Dto.CyclePeriod; }
        }

        /// <summary>
        /// CHG-v1.1.0-13：本行账单对应的缴费对象（应缴明细按业主聚合后，
        /// 表格需逐行标明该欠费属于哪套房产/哪个车位/业主直缴）。
        /// </summary>
        public string ObjectText
        {
            get
            {
                if (Dto == null) { return "—"; }
                if (Dto.OwnerId.HasValue && !Dto.PropertyId.HasValue && !Dto.ParkingId.HasValue) { return "业主直缴"; }
                if (Dto.ParkingId.HasValue) { return "车位 " + (string.IsNullOrEmpty(Dto.SpaceNo) ? "—" : Dto.SpaceNo); }
                // CHG-v1.2.0-33：逐行「缴费对象」与下拉同口径补出单元（楼栋 单元 房号；单元缺失自动省略）
                string building = string.IsNullOrEmpty(Dto.BuildingNo) ? string.Empty : Dto.BuildingNo + " ";
                string unitText = string.IsNullOrEmpty(Dto.UnitNo) ? string.Empty : Dto.UnitNo.Trim();
                if (unitText.Length > 0 && !unitText.EndsWith("单元", StringComparison.Ordinal)) { unitText += "单元"; }
                string unit = unitText.Length == 0 ? string.Empty : unitText + " ";
                string room = string.IsNullOrEmpty(Dto.RoomNo) ? (Dto.PropertyNo ?? "—") : Dto.RoomNo;
                return (building + unit + room).Trim();
            }
        }

        public decimal UnpaidAmount { get { return Dto.Amount - Dto.PaidAmount; } }

        public string StatusText
        {
            get
            {
                switch (Dto.Status)
                {
                    case BillStatus.Paid: return "已结清";
                    case BillStatus.Partial: return "部分缴";
                    case BillStatus.Overdue: return "逾期";
                    case BillStatus.Draft: return "草稿";
                    default: return "未缴";
                }
            }
        }

        public Brush StatusBrush
        {
            get
            {
                switch (Dto.Status)
                {
                    case BillStatus.Paid: return Br("#12805C");
                    case BillStatus.Overdue: return Br("#D64545");
                    case BillStatus.Draft: return Br("#98A2B3");
                    default: return Br("#1F4B43");
                }
            }
        }

        public Brush StatusBg
        {
            get
            {
                switch (Dto.Status)
                {
                    case BillStatus.Paid: return Br("#E8F7F1");
                    case BillStatus.Overdue: return Br("#FDECEC");
                    case BillStatus.Draft: return Br("#F1F3F7");
                    default: return Br("#E9F0EE");
                }
            }
        }

        private static Brush Br(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }
    }

    /// <summary>缴费房产选项（PG-FIN-03 左表单，T4F-3-1）。</summary>
    public class PropertyPaymentOption
    {
        /// <summary>v2.3.0：服务端稳定缴费对象键（payer:/name:/parking:/property:）。</summary>
        public string PayerKey { get; set; }

        /// <summary>
        /// CHG-v1.1.0-13：收款登记改为**按业主聚合**（一个业主一行，右侧列出其全部欠费项目）。
        /// 该字段为主口径；为空表示账单找不到缴费人（无主对象），退化为按对象分组。
        /// </summary>
        public int? PayerOwnerId { get; set; }

        /// <summary>无缴费人时的兜底对象：0 房产／1 车位／2 业主直缴。</summary>
        public int FallbackObjectKind { get; set; }
        public int FallbackObjectId { get; set; }

        /// <summary>
        /// CHG-v1.1.0-18：自定义缴费对象名称（租户/广告商/外部单位等无档案对象，账单 payer_name）。
        /// 非空时按名称聚合与取应缴明细，不使用房产/车位/业主口径。
        /// </summary>
        public string PayerName { get; set; }

        public string OwnerName { get; set; }

        /// <summary>名下缴费对象摘要：如「1号楼 101、车位 B1-01」；无房产/车位时为「业主直缴」。</summary>
        public string ObjectSummary { get; set; }

        /// <summary>CHG-v1.1.0-14：主房产楼栋 / 房号（下拉固定四段展示：姓名 / 楼栋 / 房号 / 欠费 N 笔）。</summary>
        public string BuildingNo { get; set; }
        public string RoomNo { get; set; }

        /// <summary>
        /// CHG-v1.2.0-33：单元号（业主-房产关系绑定的房产带单元时自动带出）。
        /// 与 BuildingNo / RoomNo 同源（同一套主房产），用于把下拉展示补成「楼栋/单元/房号」。
        /// </summary>
        public string UnitNo { get; set; }

        /// <summary>
        /// CHG-v1.1.2-53：车位编号。缴费人名下**没有房产**（只有车位，或业主直缴未绑房产）时，
        /// 下拉用「车位 X」定位缴费对象，避免楼栋/房号两段都退化成「—」、同名缴费人无法分辨。
        /// </summary>
        public string SpaceNo { get; set; }
        /// <summary>CHG-v1.1.2-53：名下车位数量（&gt;1 时下拉标注「等 N 个」）。</summary>
        public int SpaceCount { get; set; }

        public int DueCount { get; set; }

        /// <summary>
        /// CHG-v1.2.0-33：展示地址「楼栋/单元/房号」——单元缺失时自动省略该段（无单元房产不出现多余分隔符）。
        /// 口径与「收支明细流水」「欠费台账」的楼栋/房号/单元列一致（单元号补「单元」后缀）。
        /// </summary>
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
        /// CHG-v1.1.0-14：固定四段展示「业主姓名 · 楼栋 · 房号 · 欠费 N 笔」（不再列出欠费项目清单）。
        /// CHG-v1.2.0-33：楼栋/房号两段合并为「楼栋/单元/房号」一段（单元自动补全），
        /// 即「业主姓名 · 楼栋/单元/房号 · 欠费 N 笔」——更短、且与退款页关联对象格式统一。
        /// </summary>
        public string DisplayText
        {
            get
            {
                string name = string.IsNullOrEmpty(OwnerName) ? "（未绑定业主）" : OwnerName;
                if (!string.IsNullOrEmpty(PayerName))
                {
                    // CHG-v1.1.0-18：自定义缴费对象无楼栋/房号，按「名称 · 自定义缴费对象 · 欠费 N 笔」展示
                    return PayerName + " · 自定义缴费对象 · 欠费 " + DueCount + " 笔";
                }
                string address = AddressPathText;
                if (!string.IsNullOrEmpty(address))
                {
                    return name + " · " + address + " · 欠费 " + DueCount + " 笔";
                }
                // CHG-v1.1.2-53：无房产的缴费人（车主 / 未绑房产的业主）用「车位 X / 业主直缴」兜底，
                // 不再输出「姓名 · — · — · 欠费 N 笔」这种分辨不出缴费对象的下拉项。
                string label = string.IsNullOrEmpty(SpaceNo)
                    ? "业主直缴"
                    : "车位 " + SpaceNo + (SpaceCount > 1 ? " 等 " + SpaceCount + " 个" : string.Empty);
                return name + " · " + label + " · 欠费 " + DueCount + " 笔";
            }
        }
    }

    /// <summary>
    /// 收款登记页（PG-FIN-03，UC-FIN-003/011，BR-FIN-02/08；T4F-3-1 三合计/经手人/收款日期/收据模板/确认弹窗）。
    /// CHG-v1.1.2-51：下线「多缴自动转入预存账户」提示与链路，改为止付提示（收款金额不得超过账单未收金额）。
    /// </summary>
    public class PaymentEntryViewModel : FinancePageViewModel
    {
        private PropertyPaymentOption _selectedProperty;
        private PaymentBillRow _selectedBill;
        private decimal _payAmount;
        /// <summary>CHG-v1.5.0-04：收款抹零金额（直接冲减账单应收；上限 = 未收金额）。</summary>
        private decimal _roundingAmount;
        /// <summary>「本次收款金额 ↔ 抹零金额」联动重入保护。</summary>
        private bool _syncingAmounts;
        private int _payMethod;
        private DateTime _payDate;
        private bool _printReceipt = true;
        private string _amountWarnText = string.Empty;
        private string _receivableTotalText = "¥0.00";
        private string _paidTotalText = "¥0.00";
        private string _unpaidTotalText = "¥0.00";
        private string _receiptPayeeText = "—";
        private string _receiptItemText = "—";
        private string _receiptMethodText = "现金";
        private string _receiptUnitText = "安怡物业服务中心";
        private string _receiptHandlerText;
        private string _receiptAmountCapitalText = "零元整";
        private string _receiptAmountLowerText = "¥0.00";
        private bool _isConfirmVisible;
        private string _confirmText = string.Empty;
        private string _propertySearchKeyword = string.Empty;
        private string _remark = string.Empty;
        /// <summary>CHG-v1.1.0-13：经手人（可自行填写；留空时回落为当前管理员名称）。</summary>
        private string _handlerName = string.Empty;
        /// <summary>收据卡片「收款流水号」（统一收款时显示）。</summary>
        private string _batchNoText = string.Empty;
        /// <summary>
        /// CHG-v2.3.1-01：收款后的刷新由协调器显式 await，程序化切换缴费对象时
        /// 暂时关闭 setter 的 fire-and-forget 加载，避免对象列表已更新而应缴明细仍旧。
        /// </summary>
        private bool _suppressPropertyAutoLoad;
        private readonly System.Collections.Generic.List<PropertyPaymentOption> _allProperties = new System.Collections.Generic.List<PropertyPaymentOption>();
        private const int PickerPageSize = 20;
        private readonly DispatcherTimer _propertySearchDebounce;
        private int _propertyPage = 1;
        private int _propertyTotal;
        private int _propertySearchSeq;
        private int _billPage = 1;
        private int _billTotal;
        private int _billLoadSeq;

        /// <summary>CHG-v1.2.0-31：「清理已结清记录」确认弹窗与待清理账单。</summary>
        private bool _isArchiveConfirmVisible;
        private string _archiveConfirmText = string.Empty;
        private System.Collections.Generic.List<int> _archiveBillIds;

        /// <summary>
        /// CHG-v1.2.0-23：收款入账后账单余额/状态变化 → 通知外层刷新顶部铃铛待办数。
        /// </summary>
        public event Action DataChanged;

        private void RaiseDataChanged()
        {
            Action handler = DataChanged;
            if (handler != null)
            {
                handler();
            }
        }

        public PaymentEntryViewModel(IApiClient api) : base(api)
        {
            _payDate = DateTime.Today;
            _propertySearchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _propertySearchDebounce.Tick += async (s, e) =>
            {
                _propertySearchDebounce.Stop();
                await LoadPropertyPageAsync(1);
            };
            var session = SessionManager.Instance.Current;
            _receiptHandlerText = session == null ? "系统管理员" : session.DisplayName;
            ConfirmCommand = new RelayCommand(RequestConfirm);
            ConfirmPaymentCommand = new AsyncRelayCommand(ConfirmPaymentAsync);
            CancelConfirmCommand = new RelayCommand(() => IsConfirmVisible = false);
            ExportReceiptTemplateCommand = new AsyncRelayCommand(ExportReceiptTemplateAsync);
            // CHG-v1.2.0-31/-32：应缴明细记录管理（清理已结清）与导出归档
            RequestArchiveSettledCommand = new RelayCommand(RequestArchiveSettled);
            ConfirmArchiveSettledCommand = new AsyncRelayCommand(ConfirmArchiveSettledAsync);
            CancelArchiveSettledCommand = new RelayCommand(() =>
            {
                IsArchiveConfirmVisible = false;
                _archiveBillIds = null;
            });
            ExportArrearDetailsCommand = new AsyncRelayCommand(ExportArrearDetailsAsync);
            PropertyPrevPageCommand = new AsyncRelayCommand(() => LoadPropertyPageAsync(_propertyPage - 1), () => CanPropertyPrev);
            PropertyNextPageCommand = new AsyncRelayCommand(() => LoadPropertyPageAsync(_propertyPage + 1), () => CanPropertyNext);
            BillsPrevPageCommand = new AsyncRelayCommand(() => LoadCurrentBillPageAsync(_billPage - 1), () => CanBillsPrev);
            BillsNextPageCommand = new AsyncRelayCommand(() => LoadCurrentBillPageAsync(_billPage + 1), () => CanBillsNext);
            _ = LoadAsync();
            _ = LoadDefaultHandlerAsync();
        }

        /// <summary>
        /// CHG-v1.1.0-14：经手人默认值取「管理员个人设置」里的名字（未设置则回落登录显示名）。
        /// </summary>
        private async Task LoadDefaultHandlerAsync()
        {
            try
            {
                UserProfileDto profile = await Api.GetProfileAsync();
                if (profile != null && !string.IsNullOrWhiteSpace(profile.DisplayName))
                {
                    _receiptHandlerText = profile.DisplayName.Trim();
                    OnPropertyChanged(nameof(EffectiveHandlerName));
                    OnPropertyChanged(nameof(ReceiptHandlerText));
                    OnPropertyChanged(nameof(HandlerPlaceholderText));
                }
            }
            catch (Exception)
            {
                // 取个人信息失败不阻断收款登记（回落登录显示名）
            }
        }

        public ObservableCollection<PropertyPaymentOption> Properties { get; } = new ObservableCollection<PropertyPaymentOption>();

        public ObservableCollection<PaymentBillRow> Bills { get; } = new ObservableCollection<PaymentBillRow>();

        public string PropertySearchKeyword
        {
            get { return _propertySearchKeyword; }
            set
            {
                if (SetProperty(ref _propertySearchKeyword, value))
                {
                    _propertySearchDebounce.Stop();
                    _propertySearchDebounce.Start();
                }
            }
        }

        public string PropertyPageText
        {
            get { return "共 " + _propertyTotal + " 条 · 第 " + _propertyPage + "/" + LastPropertyPage + " 页"; }
        }

        public int LastPropertyPage
        {
            get { return _propertyTotal <= 0 ? 1 : ((_propertyTotal + PickerPageSize - 1) / PickerPageSize); }
        }

        public bool CanPropertyPrev { get { return _propertyPage > 1; } }
        public bool CanPropertyNext { get { return _propertyPage < LastPropertyPage; } }
        public IAsyncRelayCommand PropertyPrevPageCommand { get; }
        public IAsyncRelayCommand PropertyNextPageCommand { get; }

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

        /// <summary>
        /// CHG-v1.4.0-09（欠费台账「收款」一键跳转）：预置缴费对象搜索关键字。
        /// 口径：把关键字写进搜索框 → 触发过滤（ApplyPropertyFilter 在无当前选中时自动选中第一条命中项）
        /// → 该缴费对象的应缴明细随之加载，用户可直接勾选收款。
        /// 关键字由欠费台账按「楼栋/单元/房号」优先给出（同名业主也能唯一命中）。
        /// </summary>
        public void ApplyPreset(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword)) { return; }
            PropertySearchKeyword = keyword.Trim();
            _propertySearchDebounce.Stop();
            _ = LoadPropertyPageAsync(1);
            OnPropertyChanged(nameof(PresetHintText));
        }

        /// <summary>预置提示（供页面状态条展示「本次从欠费台账带入的检索条件」）。</summary>
        public string PresetHintText
        {
            get
            {
                return string.IsNullOrWhiteSpace(_propertySearchKeyword)
                    ? string.Empty
                    : "已按「" + _propertySearchKeyword.Trim() + "」检索缴费对象";
            }
        }

        public string Remark
        {
            get { return _remark; }
            set { SetProperty(ref _remark, value); }
        }

        /// <summary>
        /// CHG-v1.1.0-13：经手人文本（用户可填写）。留空时按当前登录管理员名称落款，不阻断收款。
        /// </summary>
        public string HandlerName
        {
            get { return _handlerName; }
            set
            {
                if (SetProperty(ref _handlerName, value))
                {
                    OnPropertyChanged(nameof(EffectiveHandlerName));
                    OnPropertyChanged(nameof(ReceiptHandlerText));
                    UpdateReceiptPreview();
                }
            }
        }

        /// <summary>实际落款经手人：填写值优先，留空回落管理员名。</summary>
        public string EffectiveHandlerName
        {
            get { return string.IsNullOrWhiteSpace(_handlerName) ? _receiptHandlerText : _handlerName.Trim(); }
        }

        /// <summary>经手人输入框占位提示（默认值提示管理员名）。</summary>
        public string HandlerPlaceholderText { get { return "默认：" + _receiptHandlerText + "（可自行填写）"; } }

        /// <summary>收据卡片「收款流水号」（统一收款才有值，单张为空）。</summary>
        public string BatchNoText { get { return _batchNoText; } private set { SetProperty(ref _batchNoText, value); } }

        public bool HasBatchNo { get { return !string.IsNullOrEmpty(_batchNoText); } }

        /// <summary>CHG-v1.1.0-14：最近一次收款的实际明细（供导出打印模板使用，多张账单逐项列出）。</summary>
        private System.Collections.Generic.List<ReceiptTemplateItemRequest> _lastPaidItems
            = new System.Collections.Generic.List<ReceiptTemplateItemRequest>();

        /// <summary>CHG-v1.1.0-16：最近一次收款的收款流水号（导出模板用，不依赖界面刷新时序）。</summary>
        private string _lastPaidBatchNo = string.Empty;

        /// <summary>
        /// CHG-v1.1.0-20：收据预览/导出锁定在「本次收款」上下文。
        /// 根因：收款后重载待缴列表会让该缴费对象从下拉消失（欠费结清），
        /// 内部刷新会把 SelectedProperty 切到列表首项、把勾选与选中账单清空，
        /// 进而触发 UpdateReceiptPreview 用「新选中态」重算——表现为收款后收据卡片的
        /// 缴款人/项目/金额被清空、导出模板时缴款人与「缴费对象」列错位（显示成别的缴费对象）。
        /// 处置：收款成功即锁定预览与导出的数据源（缴款人/是否自定义缴费人/明细/流水号），
        /// 直到用户主动勾选或选择账单时才解锁回到实时预览。
        /// </summary>
        private bool _receiptPreviewLocked;

        /// <summary>CHG-v1.1.0-20：本次收款的实际缴款人（收款前捕获，不受列表刷新影响）。</summary>
        private string _lastPaidPayeeName = string.Empty;

        /// <summary>CHG-v1.1.0-20：本次收款是否为自定义缴费对象（决定模板是否过滤「缴费对象」列）。</summary>
        private bool _lastPaidCustomPayer;

        /// <summary>最近一次导出的模板文件路径（用于状态提示）。</summary>
        private string _exportedFilePath = string.Empty;
        public string ExportedFilePath { get { return _exportedFilePath; } private set { SetProperty(ref _exportedFilePath, value); } }

        /// <summary>是否已有可导出的收款明细。</summary>
        public bool CanExportTemplate
        {
            get { return _lastPaidItems.Count > 0 || Bills.Any(x => x.IsChecked); }
        }

        private static ReceiptTemplateItemRequest ToTemplateItem(PaymentBillRow row)
        {
            return new ReceiptTemplateItemRequest
            {
                BillNo = row.NoText,
                // CHG-v1.1.0-20：自定义缴费对象账单的「缴费对象」即手工填写的缴费人名称，
                // 明细文本为空或「—」时用账单缴费人兜底，保证模板列过滤判定（对象＝缴款人）成立。
                ObjectText = ResolveObjectText(row),
                ChargeItemName = row.Dto.ChargeItemName,
                CyclePeriod = row.Dto.CyclePeriod,
                Amount = row.UnpaidAmount > 0 ? row.UnpaidAmount : row.Dto.Amount
            };
        }

        private static string ResolveObjectText(PaymentBillRow row)
        {
            string text = row == null ? null : row.ObjectText;
            if (!string.IsNullOrWhiteSpace(text) && text != "—") { return text; }
            string payer = row == null || row.Dto == null ? null : row.Dto.PayerName;
            return string.IsNullOrWhiteSpace(payer) ? (text ?? "—") : payer.Trim();
        }

        public PropertyPaymentOption SelectedProperty
        {
            get { return _selectedProperty; }
            set
            {
                if (SetProperty(ref _selectedProperty, value))
                {
                    OnPropertyChanged(nameof(BillsTitleText));
                    // v2.3.1：收款后刷新需要显式等待应缴明细替换完成，不能由 setter 脱离命令链后台运行。
                    if (!_suppressPropertyAutoLoad)
                    {
                        _ = LoadPropertyBillsAsync(value, false);
                    }
                }
            }
        }

        /// <summary>应缴明细区块标题（CHG-v1.1.0-12：去掉括号与括号内内容，只保留「应缴明细」）。</summary>
        public string BillsTitleText { get { return "应缴明细"; } }

        /// <summary>CHG-v1.1.0-12：全选（勾选当前缴费对象下全部账单）。</summary>
        public bool IsSelectAllBills
        {
            get { return Bills.Count > 0 && Bills.All(x => x.IsChecked); }
            set
            {
                // 全选只勾选可收款账单（已结清/无应缴的行不参与收款）
                foreach (PaymentBillRow row in Bills) { row.IsChecked = value && row.UnpaidAmount > 0; }
                NotifyBillSelectionChanged();
            }
        }

        public int CheckedBillCount { get { return Bills.Count(x => x.IsChecked); } }

        public bool HasCheckedBills { get { return CheckedBillCount > 0; } }

        /// <summary>已勾选账单的未收合计（批量收款金额口径）。</summary>
        public decimal CheckedUnpaidAmount { get { return Bills.Where(x => x.IsChecked).Sum(x => x.UnpaidAmount); } }

        public string CheckedBillsText
        {
            get
            {
                int count = CheckedBillCount;
                return count == 0
                    ? "未勾选账单"
                    : ("已选 " + count + " 张 · 合计 ¥" + CheckedUnpaidAmount.ToString("N2"));
            }
        }

        /// <summary>是否处于统一收款模式（勾选 ≥2 张时金额按合计锁定）。</summary>
        public bool IsBatchPayment { get { return CheckedBillCount >= 2; } }

        private void NotifyBillSelectionChanged()
        {
            OnPropertyChanged(nameof(IsSelectAllBills));
            OnPropertyChanged(nameof(CheckedBillCount));
            OnPropertyChanged(nameof(HasCheckedBills));
            OnPropertyChanged(nameof(CheckedUnpaidAmount));
            OnPropertyChanged(nameof(CheckedBillsText));
            OnPropertyChanged(nameof(IsBatchPayment));
            OnPropertyChanged(nameof(PayAmountHintText));
            OnPropertyChanged(nameof(CanRoundOff));
            // CHG-v1.2.0-31：应缴明细记录管理（已结清条数 / 按钮可用态）
            OnPropertyChanged(nameof(SettledBillCount));
            OnPropertyChanged(nameof(CanArchiveSettled));
            if (IsBatchPayment)
            {
                ResetRoundingAmount();             // CHG-v1.5.0-04：统一收款不适用抹零
                PayAmount = CheckedUnpaidAmount;   // 统一收款：按勾选账单欠费合计锁定
            }
            else if (CheckedBillCount == 1)
            {
                var only = Bills.First(x => x.IsChecked);
                SelectedBill = only;
            }
            else
            {
                SelectedBill = null;
            }
            UpdateReceiptPreview();
        }

        /// <summary>收款金额提示（单张可改、多张锁定为合计）。</summary>
        public string PayAmountHintText
        {
            get
            {
                if (CheckedBillCount == 0) { return "请先勾选待缴账单"; }
                if (IsBatchPayment) { return "统一收款：按勾选账单欠费合计收款（不支持部分缴）"; }
                return "单张收款：可修改金额（不超过应缴金额），支持部分缴";
            }
        }

        public PaymentBillRow SelectedBill
        {
            get { return _selectedBill; }
            set
            {
                if (SetProperty(ref _selectedBill, value))
                {
                    OnBillSelected();
                }
            }
        }

        public decimal PayAmount
        {
            get { return _payAmount; }
            set
            {
                if (SetProperty(ref _payAmount, value))
                {
                    // CHG-v1.5.0-06（负责人 2026-10-11 反馈「应收 2410 / 收款 2200 被自动抹零 210」）：
                    // 收款金额**不再反推抹零** —— 抹零必须由用户手动填写；没有抹零需求时保持 0，
                    // 少收的差额按「部分缴」留在账单上，不会被强制抹掉。
                    UpdateAmountWarn();
                    UpdateReceiptPreview();
                }
            }
        }

        /// <summary>
        /// CHG-v1.5.0-04（负责人 2026-10-11 裁定）：收款抹零金额（元）——
        /// **直接冲减该账单应收**，使「应收 = 实收」结清；上限 = 未收金额（允许整单减免）；
        /// CHG-v1.5.0-06：**仅手动输入**（收款金额不再反推抹零）；用户填写抹零后，
        /// 「本次收款金额」自动调整为「未收 − 抹零」；统一收款（勾选 ≥2 张）不适用。
        /// </summary>
        public decimal RoundingAmount
        {
            get { return _roundingAmount; }
            set
            {
                if (!SetProperty(ref _roundingAmount, value)) { return; }
                if (!_syncingAmounts && !IsBatchPayment && _selectedBill != null)
                {
                    _syncingAmounts = true;
                    try
                    {
                        decimal target = _selectedBill.UnpaidAmount - value;
                        if (target < 0m) { target = 0m; }
                        if (_payAmount != target) { SetProperty(ref _payAmount, target, nameof(PayAmount)); }
                    }
                    finally { _syncingAmounts = false; }
                }
                UpdateAmountWarn();
                UpdateReceiptPreview();
            }
        }

        /// <summary>CHG-v1.5.0-04：抹零是否可用（统一收款 / 未选账单时不可用）。</summary>
        public bool CanRoundOff { get { return !IsBatchPayment && _selectedBill != null; } }

        /// <summary>CHG-v1.5.0-04：重置抹零（切换账单 / 重新加载时，避免带上一次的值）。</summary>
        private void ResetRoundingAmount()
        {
            _syncingAmounts = true;
            try
            {
                if (_roundingAmount != 0m) { SetProperty(ref _roundingAmount, 0m, nameof(RoundingAmount)); }
            }
            finally { _syncingAmounts = false; }
        }

        public int PayMethod
        {
            get { return _payMethod; }
            set
            {
                if (SetProperty(ref _payMethod, value))
                {
                    OnPropertyChanged(nameof(PayMethodText));
                    UpdateReceiptPreview();
                }
            }
        }

        public DateTime PayDate
        {
            get { return _payDate; }
            set { SetProperty(ref _payDate, value); }
        }

        public bool PrintReceipt { get { return _printReceipt; } set { SetProperty(ref _printReceipt, value); } }

        public string PayMethodText
        {
            get
            {
                switch (PayMethod)
                {
                    case 0: return "现金";
                    case 2: return "微信";
                    case 3: return "银行转账";
                    case 4: return "POS";
                    default: return "转账";
                }
            }
        }

        public string ReceivableTotalText { get { return _receivableTotalText; } private set { SetProperty(ref _receivableTotalText, value); } }

        public string PaidTotalText { get { return _paidTotalText; } private set { SetProperty(ref _paidTotalText, value); } }

        public string UnpaidTotalText { get { return _unpaidTotalText; } private set { SetProperty(ref _unpaidTotalText, value); } }

        /// <summary>CHG-v1.1.2-51：收款金额超限提示（原「多缴自动转入预存账户」提示已下线）。</summary>
        public string AmountWarnText { get { return _amountWarnText; } private set { SetProperty(ref _amountWarnText, value); } }

        public string ReceiptPayeeText { get { return _receiptPayeeText; } private set { SetProperty(ref _receiptPayeeText, value); } }

        public string ReceiptItemText { get { return _receiptItemText; } private set { SetProperty(ref _receiptItemText, value); } }

        public string ReceiptMethodText { get { return _receiptMethodText; } private set { SetProperty(ref _receiptMethodText, value); } }

        public string ReceiptUnitText { get { return _receiptUnitText; } private set { SetProperty(ref _receiptUnitText, value); } }

        /// <summary>CHG-v1.1.0-13：收据落款经手人 = 用户填写值，留空回落管理员名。</summary>
        public string ReceiptHandlerText { get { return EffectiveHandlerName; } }

        public string ReceiptAmountCapitalText { get { return _receiptAmountCapitalText; } private set { SetProperty(ref _receiptAmountCapitalText, value); } }

        public string ReceiptAmountLowerText { get { return _receiptAmountLowerText; } private set { SetProperty(ref _receiptAmountLowerText, value); } }

        public bool IsConfirmVisible
        {
            get { return _isConfirmVisible; }
            private set { SetProperty(ref _isConfirmVisible, value); }
        }

        public string ConfirmText
        {
            get { return _confirmText; }
            private set { SetProperty(ref _confirmText, value); }
        }

        public IRelayCommand ConfirmCommand { get; }

        public IAsyncRelayCommand ConfirmPaymentCommand { get; }

        public IRelayCommand CancelConfirmCommand { get; }

        /// <summary>CHG-v1.1.0-14：导出「收据打印模板」（替代原「打印收据」，收据号已下线）。</summary>
        public IAsyncRelayCommand ExportReceiptTemplateCommand { get; }

        /// <summary>CHG-v1.2.0-31：应缴明细「批量删除已结清记录」——打开确认弹窗。</summary>
        public IRelayCommand RequestArchiveSettledCommand { get; }

        /// <summary>CHG-v1.2.0-31：确认清理（归档）已结清记录。</summary>
        public IAsyncRelayCommand ConfirmArchiveSettledCommand { get; }

        /// <summary>CHG-v1.2.0-31：取消清理。</summary>
        public IRelayCommand CancelArchiveSettledCommand { get; }

        /// <summary>CHG-v1.2.0-32：导出应缴明细 PDF（清理前归档留痕）。</summary>
        public IAsyncRelayCommand ExportArrearDetailsCommand { get; }

        /// <summary>CHG-v1.2.0-31：清理确认弹窗可见性。</summary>
        public bool IsArchiveConfirmVisible
        {
            get { return _isArchiveConfirmVisible; }
            private set { SetProperty(ref _isArchiveConfirmVisible, value); }
        }

        /// <summary>CHG-v1.2.0-31：清理确认弹窗文案（写明条数与「不影响账务记录」的口径）。</summary>
        public string ArchiveConfirmText
        {
            get { return _archiveConfirmText; }
            private set { SetProperty(ref _archiveConfirmText, value); }
        }

        /// <summary>CHG-v1.2.0-31：当前应缴明细里已结清的记录条数（按钮提示用）。</summary>
        public int SettledBillCount
        {
            get { return Bills.Count(x => x.Dto != null && x.UnpaidAmount <= 0 && x.Dto.Status != BillStatus.Draft); }
        }

        /// <summary>CHG-v1.2.0-31：是否存在可清理的已结清记录（控制按钮可用态）。</summary>
        public bool CanArchiveSettled { get { return SettledBillCount > 0; } }

        public async Task LoadAsync()
        {
            await RunAsync(async () =>
            {
                await LoadPropertyPageAsync(1);
                if (Properties.Count == 0)
                {
                    ReceivableTotalText = PaidTotalText = UnpaidTotalText = "¥0.00";
                }
            }, "待缴账单已加载");
        }

        /// <summary>
        /// v2.3.0：服务端检索并分页加载缴费对象，每页 20 条。
        /// v2.3.1：重载缴费对象候选。
        /// awaitSelectedBills=true 时，选中对象后的应缴明细也必须在本次调用返回前完成替换，
        /// 用于收款/清理等写操作后的同页收敛；普通搜索与翻页仍按交互式异步加载。
        /// </summary>
        private async Task LoadPropertyPageAsync(
            int pageIndex,
            bool awaitSelectedBills = false,
            bool suppressSelectedBillsStatus = false)
        {
            int target = pageIndex < 1 ? 1 : pageIndex;
            int seq = ++_propertySearchSeq;
            try
            {
                PageResult<BillPayerOptionDto> page = await Api.QueryBillPayerOptionsAsync(new BillPayerQueryRequest
                {
                    PageIndex = target,
                    PageSize = PickerPageSize,
                    Keyword = string.IsNullOrWhiteSpace(PropertySearchKeyword) ? null : PropertySearchKeyword.Trim(),
                    CandidateMode = BillCandidateMode.AllPublished,
                    ArrearsOnly = true,
                    ExcludeArchived = true
                });
                if (seq != _propertySearchSeq) { return; }

                int last = page.Total <= 0 ? 1 : ((page.Total + PickerPageSize - 1) / PickerPageSize);
                if (target > last)
                {
                    target = last;
                    page = await Api.QueryBillPayerOptionsAsync(new BillPayerQueryRequest
                    {
                        PageIndex = target,
                        PageSize = PickerPageSize,
                        Keyword = string.IsNullOrWhiteSpace(PropertySearchKeyword) ? null : PropertySearchKeyword.Trim(),
                        CandidateMode = BillCandidateMode.AllPublished,
                        ArrearsOnly = true,
                        ExcludeArchived = true
                    });
                    if (seq != _propertySearchSeq) { return; }
                }

                _propertyTotal = page.Total;
                _propertyPage = target;
                _allProperties.Clear();
                foreach (BillPayerOptionDto dto in page.Items)
                {
                    _allProperties.Add(new PropertyPaymentOption
                    {
                        PayerKey = dto.PayerKey,
                        PayerOwnerId = dto.PayerOwnerId,
                        PayerName = string.IsNullOrWhiteSpace(dto.PayerName) ? null : dto.PayerName.Trim(),
                        FallbackObjectKind = dto.ObjectKind,
                        FallbackObjectId = dto.ObjectId,
                        OwnerName = dto.OwnerName ?? "",
                        BuildingNo = dto.BuildingNo,
                        UnitNo = dto.UnitNo,
                        RoomNo = dto.RoomNo,
                        SpaceNo = dto.SpaceNo,
                        SpaceCount = dto.SpaceCount,
                        DueCount = dto.BillCount
                    });
                }

                PropertyPaymentOption selected = _selectedProperty == null
                    ? null
                    : _allProperties.FirstOrDefault(x => IsSameOption(x, _selectedProperty));
                Properties.Clear();
                foreach (PropertyPaymentOption option in _allProperties) { Properties.Add(option); }
                RaisePropertyPageState();

                // 原对象仍有欠费则保留；否则切到当前候选首项；没有候选则进入空态。
                if (selected == null && Properties.Count > 0) { selected = Properties[0]; }
                if (awaitSelectedBills)
                {
                    await SelectPropertyForRefreshAsync(selected, suppressSelectedBillsStatus);
                }
                else
                {
                    SelectedProperty = selected;
                    if (selected == null) { ClearBillSnapshot(); }
                }
            }
            catch (Exception ex)
            {
                if (seq == _propertySearchSeq)
                {
                    ErrorText = "缴费对象加载失败：" + ex.Message;
                }
            }
        }

        private void RaisePropertyPageState()
        {
            OnPropertyChanged(nameof(PropertyPageText));
            OnPropertyChanged(nameof(LastPropertyPage));
            OnPropertyChanged(nameof(CanPropertyPrev));
            OnPropertyChanged(nameof(CanPropertyNext));
            PropertyPrevPageCommand.NotifyCanExecuteChanged();
            PropertyNextPageCommand.NotifyCanExecuteChanged();
        }

        /// <summary>判断两个下拉项是否指向同一缴费人（无缴费人时退化为同一兜底对象）。</summary>
        private static bool IsSameOption(PropertyPaymentOption a, PropertyPaymentOption b)
        {
            if (a == null || b == null) { return false; }
            if (!string.IsNullOrWhiteSpace(a.PayerKey) || !string.IsNullOrWhiteSpace(b.PayerKey))
            {
                return string.Equals(a.PayerKey ?? string.Empty, b.PayerKey ?? string.Empty, StringComparison.Ordinal);
            }
            // CHG-v1.1.0-18：自定义缴费对象按名称识别（与业主/对象口径互斥）
            if (!string.IsNullOrEmpty(a.PayerName) || !string.IsNullOrEmpty(b.PayerName))
            {
                return string.Equals(a.PayerName, b.PayerName, StringComparison.OrdinalIgnoreCase);
            }
            if (a.PayerOwnerId.HasValue || b.PayerOwnerId.HasValue) { return a.PayerOwnerId == b.PayerOwnerId; }
            return a.FallbackObjectKind == b.FallbackObjectKind && a.FallbackObjectId == b.FallbackObjectId;
        }

        /// <summary>
        /// CHG-v1.1.0-18：缴费人显示名 —— 自定义缴费对象取手工填写的名称，其余取业主姓名。
        /// </summary>
        private static string PayeeName(string ownerName, string payerName)
        {
            if (!string.IsNullOrWhiteSpace(payerName)) { return payerName.Trim(); }
            return ownerName ?? string.Empty;
        }

        /// <summary>
        /// CHG-v1.1.0-20：解析本次收款的缴款人 —— 优先取所选缴费对象（下拉条目），
        /// 缺失时回落本次入账账单自身的缴费人（业主姓名或自定义缴费对象名称）。
        /// </summary>
        private string ResolvePaidPayeeName(System.Collections.Generic.List<PaymentBillRow> paidRows)
        {
            if (_selectedProperty != null)
            {
                string optionName = PayeeName(_selectedProperty.OwnerName, _selectedProperty.PayerName);
                if (!string.IsNullOrWhiteSpace(optionName)) { return optionName.Trim(); }
            }
            PaymentBillRow first = paidRows == null ? null : paidRows.FirstOrDefault(x => x != null && x.Dto != null);
            if (first == null) { return string.Empty; }
            return PayeeName(first.Dto.OwnerName, first.Dto.PayerName).Trim();
        }

        /// <summary>
        /// CHG-v1.1.0-20：用户主动改动账单勾选/选中时解锁收据预览（内部刷新不会调用本方法）。
        /// </summary>
        public void NotifyUserChangedSelection()
        {
            if (!_receiptPreviewLocked) { return; }
            _receiptPreviewLocked = false;
            UpdateReceiptPreview();
        }

        /// <summary>CHG-v1.1.0-20：导出模板的缴款人 —— 有本次收款上下文时以其为准。</summary>
        private string ResolveExportPayeeName()
        {
            if (_lastPaidItems.Count > 0 && !string.IsNullOrWhiteSpace(_lastPaidPayeeName))
            {
                return _lastPaidPayeeName;
            }
            return _selectedProperty == null ? "—" : (PayeeName(_selectedProperty.OwnerName, _selectedProperty.PayerName) ?? "—");
        }

        /// <summary>CHG-v1.1.0-20：导出模板是否按「自定义缴费对象」过滤「缴费对象」列。</summary>
        private bool IsExportCustomPayer()
        {
            if (_lastPaidItems.Count > 0) { return _lastPaidCustomPayer; }
            return _selectedProperty != null && !string.IsNullOrWhiteSpace(_selectedProperty.PayerName);
        }

        private async Task LoadPropertyBillsAsync(PropertyPaymentOption option, bool suppressSuccessMessage)
        {
            if (option == null) { return; }
            // CHG-v2.3.1-01：写操作后的刷新不覆盖「收款结果」提示。
            if (suppressSuccessMessage)
            {
                await LoadBillsCoreAsync(option);
                return;
            }
            await RunAsync(() => LoadBillsCoreAsync(option), "账单已加载");
        }

        /// <summary>
        /// CHG-v2.3.1-01：程序化切换对象并显式等待明细刷新。
        /// 先清空旧快照，再查询新对象；任何旧账单都不得在收款成功后继续可见。
        /// </summary>
        private async Task SelectPropertyForRefreshAsync(PropertyPaymentOption option, bool suppressSuccessMessage)
        {
            ClearBillSnapshot();
            _suppressPropertyAutoLoad = true;
            try
            {
                SelectedProperty = option;
            }
            finally
            {
                _suppressPropertyAutoLoad = false;
            }

            if (option == null) { return; }
            if (suppressSuccessMessage)
            {
                await LoadBillsCoreAsync(option);
            }
            else
            {
                await RunAsync(() => LoadBillsCoreAsync(option), "账单已加载");
            }
        }

        /// <summary>CHG-v2.3.1-01：原子清空应缴明细相关页面状态。</summary>
        private void ClearBillSnapshot()
        {
            ++_billLoadSeq;   // 让正在返回的旧明细请求失效
            foreach (PaymentBillRow row in Bills) { row.PropertyChanged -= OnBillRowChanged; }
            Bills.Clear();
            _billTotal = 0;
            _billPage = 1;
            ReceivableTotalText = PaidTotalText = UnpaidTotalText = "¥0.00";
            SelectedBill = null;
            ResetRoundingAmount();
            PayAmount = 0m;
            AmountWarnText = string.Empty;
            NotifyBillSelectionChanged();
            RaiseBillsPageState();
        }

        private async Task LoadBillsCoreAsync(PropertyPaymentOption option)
        {
            await LoadBillPageCoreAsync(option, 1);
        }

        /// <summary>切换应缴明细页码；请求令牌保证慢返回不会覆盖最后一次选择。</summary>
        private async Task LoadCurrentBillPageAsync(int pageIndex)
        {
            PropertyPaymentOption option = SelectedProperty;
            if (option == null) { return; }
            await RunAsync(() => LoadBillPageCoreAsync(option, pageIndex), "账单已加载");
        }

        private async Task LoadBillPageCoreAsync(PropertyPaymentOption option, int pageIndex)
        {
            if (option == null) { return; }
            int seq = ++_billLoadSeq;
            int target = pageIndex < 1 ? 1 : pageIndex;
            try
            {
                PageResult<BillListItemDto> page = await Api.QueryBillsAsync(BuildBillQuery(option, target, PickerPageSize));
                if (seq != _billLoadSeq || !ReferenceEquals(option, SelectedProperty) &&
                    !IsSameOption(option, SelectedProperty))
                {
                    return;
                }

                int last = page.Total <= 0 ? 1 : ((page.Total + PickerPageSize - 1) / PickerPageSize);
                if (target > last)
                {
                    target = last;
                    page = await Api.QueryBillsAsync(BuildBillQuery(option, target, PickerPageSize));
                    if (seq != _billLoadSeq) { return; }
                }

                var pageRows = page.Items
                    .Where(x => x.Status != BillStatus.Draft)
                    .GroupBy(x => x.Id)
                    .Select(g => g.First())
                    .OrderBy(x => x.DueAt)
                    .ThenBy(x => x.Id)
                    .ToList();
                var allRows = await LoadAllBillRowsForSummaryAsync(option, seq);
                if (seq != _billLoadSeq) { return; }

                _billTotal = page.Total;
                _billPage = target;
                foreach (PaymentBillRow row in Bills) { row.PropertyChanged -= OnBillRowChanged; }
                Bills.Clear();
                foreach (BillListItemDto dto in pageRows)
                {
                    var row = new PaymentBillRow { Dto = dto };
                    row.PropertyChanged += OnBillRowChanged;
                    Bills.Add(row);
                }
                ReceivableTotalText = "¥" + allRows.Sum(x => x.Amount).ToString("N2");
                PaidTotalText = "¥" + allRows.Sum(x => x.PaidAmount).ToString("N2");
                UnpaidTotalText = "¥" + allRows.Sum(x => x.Amount - x.PaidAmount).ToString("N2");
                // CHG-v1.1.0-12：改由勾选驱动（单选/多选/全选统一收款），不再自动选中最早账单
                SelectedBill = null;
                ResetRoundingAmount();   // CHG-v1.5.0-04：重新加载应缴明细时抹零归零
                PayAmount = 0m;
                AmountWarnText = string.Empty;
                NotifyBillSelectionChanged();
                RaiseBillsPageState();
            }
            catch (Exception ex)
            {
                if (seq == _billLoadSeq)
                {
                    ErrorText = "应缴明细加载失败：" + ex.Message;
                }
            }
        }

        private BillQueryRequest BuildBillQuery(PropertyPaymentOption option, int pageIndex, int pageSize)
        {
            return new BillQueryRequest
            {
                // CHG-v1.1.0-13：有缴费人 → 按业主取全部账单（房 / 车位 / 直缴）；无缴费人 → 退化为按对象取
                PayerOwnerId = option.PayerOwnerId,
                PayerName = option.PayerName,
                OwnerId = !option.PayerOwnerId.HasValue && string.IsNullOrEmpty(option.PayerName) &&
                          option.FallbackObjectKind == 2 ? (int?)option.FallbackObjectId : null,
                PropertyId = !option.PayerOwnerId.HasValue && string.IsNullOrEmpty(option.PayerName) &&
                             option.FallbackObjectKind != 2 ? (int?)option.FallbackObjectId : null,
                CandidateMode = BillCandidateMode.AllPublished,
                ExcludeArchived = true,
                PageIndex = pageIndex,
                PageSize = pageSize
            };
        }

        /// <summary>
        /// 汇总应收/已收/未收。只用于当前缴费对象的合计，不进页面集合；按 200 条分页读取全部结果，
        /// 避免旧实现固定 200 条导致超量对象合计少算。
        /// </summary>
        private async Task<System.Collections.Generic.List<BillListItemDto>> LoadAllBillRowsForSummaryAsync(
            PropertyPaymentOption option, int seq)
        {
            var rows = new System.Collections.Generic.Dictionary<int, BillListItemDto>();
            int pageIndex = 1;
            int total = 0;
            do
            {
                PageResult<BillListItemDto> page = await Api.QueryBillsAsync(BuildBillQuery(option, pageIndex, 200));
                if (seq != _billLoadSeq) { return new System.Collections.Generic.List<BillListItemDto>(); }
                total = page.Total;
                foreach (BillListItemDto dto in page.Items)
                {
                    if (dto != null && dto.Status != BillStatus.Draft) { rows[dto.Id] = dto; }
                }
                pageIndex++;
            }
            while ((pageIndex - 1) * 200 < total);
            return rows.Values.OrderBy(x => x.DueAt).ThenBy(x => x.Id).ToList();
        }

        private void RaiseBillsPageState()
        {
            OnPropertyChanged(nameof(BillsPageText));
            OnPropertyChanged(nameof(LastBillsPage));
            OnPropertyChanged(nameof(CanBillsPrev));
            OnPropertyChanged(nameof(CanBillsNext));
            BillsPrevPageCommand.NotifyCanExecuteChanged();
            BillsNextPageCommand.NotifyCanExecuteChanged();
        }

        private void OnBillRowChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PaymentBillRow.IsChecked))
            {
                NotifyBillSelectionChanged();
            }
        }

        private void OnBillSelected()
        {
            if (_selectedBill == null)
            {
                ResetRoundingAmount();   // CHG-v1.5.0-04：无选中账单时抹零归零
                PayAmount = 0m;
                OnPropertyChanged(nameof(CanRoundOff));
                return;
            }
            ResetRoundingAmount();
            PayAmount = _selectedBill.UnpaidAmount;
            OnPropertyChanged(nameof(CanRoundOff));
        }

        /// <summary>
        /// CHG-v1.1.2-51：下线「多缴自动转入预存账户」—— 原提示承诺了一条并不闭环的业务链路
        /// （超出金额静默转入预存账户，但系统没有预存余额的查看 / 退回入口）。
        /// 现口径：收款金额不得超过该账单未收金额，超出即给出可读提示并阻止提交。
        /// </summary>
        private void UpdateAmountWarn()
        {
            if (IsBatchPayment)
            {
                AmountWarnText = string.Empty;   // 统一收款按勾选账单欠费合计核销，不支持部分缴
                return;
            }
            if (_selectedBill == null)
            {
                AmountWarnText = string.Empty;
                return;
            }
            decimal unpaid = _selectedBill.UnpaidAmount;
            // CHG-v1.5.0-04：抹零上限 = 未收金额（允许整单减免）；收款 + 抹零合计不得超过未收
            if (_roundingAmount > unpaid)
            {
                AmountWarnText = "抹零金额不能超过该账单未收金额 ¥" + unpaid.ToString("0.00");
                return;
            }
            if (PayAmount + _roundingAmount > unpaid)
            {
                var excess = PayAmount + _roundingAmount - unpaid;
                AmountWarnText = "收款金额 + 抹零金额超出应缴 ¥" + excess.ToString("0.00") +
                                 "，请调整为合计不超过该账单未收金额 ¥" + unpaid.ToString("0.00");
                return;
            }
            AmountWarnText = string.Empty;
        }

        private void UpdateReceiptPreview()
        {
            // CHG-v1.1.0-20：收款成功后卡片锁定为「本次收款」结果，内部列表刷新不再覆盖它
            if (_receiptPreviewLocked) { return; }
            if (IsBatchPayment)
            {
                ReceiptPayeeText = _selectedProperty == null ? "—" : (PayeeName(_selectedProperty.OwnerName, _selectedProperty.PayerName) ?? "—");
                ReceiptItemText = "统一收款 " + CheckedBillCount + " 笔（勾选账单合计）";
                ReceiptMethodText = PayMethodText;
                ReceiptUnitText = "安怡物业服务中心";
                ReceiptAmountLowerText = "¥" + CheckedUnpaidAmount.ToString("N2");
                ReceiptAmountCapitalText = ToChineseCapital(CheckedUnpaidAmount);
                return;
            }
            if (_selectedBill == null)
            {
                ReceiptPayeeText = "—";
                ReceiptItemText = "—";
                ReceiptAmountLowerText = "¥0.00";
                ReceiptAmountCapitalText = "零元整";
                return;
            }
            ReceiptPayeeText = PayeeName(_selectedBill.Dto.OwnerName, _selectedBill.Dto.PayerName);
            ReceiptItemText = _selectedBill.Dto.ChargeItemName + " " + _selectedBill.Dto.CyclePeriod;
            ReceiptMethodText = PayMethodText;
            ReceiptUnitText = "安怡物业服务中心";
            ReceiptAmountLowerText = "¥" + PayAmount.ToString("N2");
            ReceiptAmountCapitalText = ToChineseCapital(PayAmount);
        }

        private void RequestConfirm()
        {
            int checkedCount = CheckedBillCount;
            if (checkedCount == 0)
            {
                ErrorText = "请先勾选待缴账单";
                return;
            }
            if (checkedCount == 1)
            {
                if (_selectedBill == null)
                {
                    ErrorText = "请先勾选待缴账单";
                    return;
                }
                if (PayAmount <= 0)
                {
                    ErrorText = "收款金额必须大于 0";
                    return;
                }
                // CHG-v1.1.2-51：下线「多缴转预存」后，收款金额不得超过该账单未收金额
                // CHG-v1.5.0-04：抹零上限 = 未收金额；收款 + 抹零合计不得超过未收
                if (_roundingAmount > _selectedBill.UnpaidAmount)
                {
                    ErrorText = "抹零金额不能超过该账单未收金额 ¥" +
                                _selectedBill.UnpaidAmount.ToString("0.00");
                    return;
                }
                if (PayAmount + _roundingAmount > _selectedBill.UnpaidAmount)
                {
                    ErrorText = "收款金额不能超过该账单未收金额 ¥" +
                                _selectedBill.UnpaidAmount.ToString("0.00") + "，请调整后重新收款";
                    return;
                }
                ConfirmText = "金额 ¥" + PayAmount.ToString("0.00") +
                              (_roundingAmount > 0m ? "，抹零 ¥" + _roundingAmount.ToString("0.00") : string.Empty) +
                              "，方式：" + PayMethodText + "，确认入账？";
            }
            else
            {
                // 统一收款：按勾选账单欠费合计
                PayAmount = CheckedUnpaidAmount;
                ConfirmText = "统一收款 " + checkedCount + " 张账单，合计 ¥" + CheckedUnpaidAmount.ToString("0.00") +
                    "，方式：" + PayMethodText + "，确认入账？";
            }
            IsConfirmVisible = true;
        }

        private async Task ConfirmPaymentAsync()
        {
            PaymentBillRow bill = _selectedBill;
            decimal amount = PayAmount;
            decimal rounding = _roundingAmount;   // CHG-v1.5.0-04：收款前捕获抹零额（统一收款恒为 0）
            bool print = PrintReceipt;
            IsConfirmVisible = false;
            var checkedRows = Bills.Where(x => x.IsChecked && x.UnpaidAmount > 0).ToList();
            bool batchMode = checkedRows.Count >= 2;
            if (checkedRows.Count == 0) { return; }
            if (!batchMode && (bill == null || amount <= 0)) { return; }

            // CHG-v1.1.0-20：在提交收款前捕获「本次收款上下文」——收款后的列表刷新会让
            // 该缴费对象从下拉消失并切换选中态，故缴款人与模板口径必须在刷新前取定。
            var paidRows = batchMode ? checkedRows : new System.Collections.Generic.List<PaymentBillRow> { bill };
            string paidPayeeName = ResolvePaidPayeeName(paidRows);
            bool paidCustomPayer = paidRows.Count > 0 &&
                paidRows.All(x => x != null && x.Dto != null && !string.IsNullOrWhiteSpace(x.Dto.PayerName));
            var paidItems = paidRows.Where(x => x != null && x.Dto != null).Select(ToTemplateItem).ToList();
            if (!batchMode && paidItems.Count > 0) { paidItems[0].Amount = amount; }

            PaymentDto payment = null;
            PaymentBatchResultDto batchResult = null;
            await RunAsync(async () =>
            {
                if (batchMode)
                {
                    // CHG-v1.1.0-12：统一收款 —— 逐张按欠费全额核销，共享收款流水号
                    batchResult = await Api.CreateBatchPaymentAsync(new PaymentBatchCreateRequest
                    {
                        Items = checkedRows.Select(x => new PaymentBatchItemRequest
                        {
                            BillId = x.Dto.Id,
                            Amount = x.UnpaidAmount
                        }).ToList(),
                        PayMethod = (PayMethod)PayMethod,
                        PrintReceipt = print,
                        Remark = (Remark ?? string.Empty).Trim()
                    });
                }
                else
                {
                    payment = await Api.CreatePaymentAsync(new PaymentCreateRequest
                    {
                        BillId = bill.Dto.Id,
                        Amount = amount,
                        PayMethod = (PayMethod)PayMethod,
                        PrintReceipt = print,
                        Remark = (Remark ?? string.Empty).Trim(),
                        // CHG-v1.5.0-04：收款抹零（直接冲减该账单应收，使应收 = 实收结清）
                        RoundingAmount = rounding
                    });
                }

                // CHG-v1.1.0-20 / v2.3.1：先锁定本次收款上下文，再执行同页刷新；
                // 刷新期间清空明细也不能覆盖缴款人、项目、金额与流水号。
                _lastPaidPayeeName = paidPayeeName;
                _lastPaidCustomPayer = paidCustomPayer;
                _lastPaidItems = paidItems;
                _lastPaidBatchNo = batchMode
                    ? (batchResult == null ? string.Empty : (batchResult.BatchNo ?? string.Empty))
                    : (payment == null ? string.Empty : (payment.BatchNo ?? string.Empty));
                _receiptPreviewLocked = true;

                // v2.3.1：对象候选和应缴明细必须在确认收款命令结束前一起刷新完成。
                await LoadPropertyPageAsync(1, true, true);
                Remark = string.Empty;
                OnPropertyChanged(nameof(CanExportTemplate));
                if (batchMode && batchResult != null)
                {
                    await ApplyBatchReceiptAsync(batchResult);
                }
                else if (payment != null)
                {
                    ApplySingleReceipt(payment, bill, amount);
                }
            }, null);

            if (batchResult != null)
            {
                // CHG-v1.1.0-20：模板明细与流水号已在收款前捕获（见上方 paidItems），此处仅提示结果
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + "统一收款已入账：" + batchResult.Count + " 张账单，合计 ¥" +
                    batchResult.TotalAmount.ToString("0.00") + "，收款流水号 " + batchResult.BatchNo +
                    "（各账单号保持不变，退款/减免仍按原账单号引用）";
            }
            else if (payment != null)
            {
                // CHG-v1.1.2-51：收款口径只有「全额 / 部分缴」，不再出现「超额转预存」结果提示
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + "收款已入账 ¥" + amount.ToString("0.00") +
                    "（流水中：" + (payment.BatchNo ?? string.Empty) + "）";
            }

            // CHG-v1.2.0-23：收款成功后即时刷新顶部铃铛待办数（欠费催缴项随余额变化）
            if (batchResult != null || payment != null)
            {
                RaiseDataChanged();
            }
        }

        /// <summary>
        /// CHG-v1.1.0-15：统一收款模板预览 —— 收据号已前后端下线，
        /// 「收款流水号」即本批流水号（与收支明细流水「关联单据」同一编号）。
        /// </summary>
        private Task ApplyBatchReceiptAsync(PaymentBatchResultDto result)
        {
            BatchNoText = result.BatchNo;
            // CHG-v1.1.0-20：缴款人取收款前捕获的上下文（不再依赖刷新后的选中态）
            ReceiptPayeeText = string.IsNullOrWhiteSpace(_lastPaidPayeeName) ? "—" : _lastPaidPayeeName;
            var names = _lastPaidItems.Select(x => x.ChargeItemName).Where(x => !string.IsNullOrEmpty(x));
            if (names.Count() == 0)
            {
                names = Bills.Where(x => x.IsChecked).Select(x => x.Dto.ChargeItemName).Where(x => !string.IsNullOrEmpty(x));
            }
            ReceiptItemText = "统一收款 " + result.Count + " 笔：" + string.Join("、", names.Distinct());
            ReceiptMethodText = PayMethodText;
            ReceiptUnitText = "安怡物业服务中心";
            ReceiptAmountLowerText = "¥" + result.TotalAmount.ToString("N2");
            ReceiptAmountCapitalText = ToChineseCapital(result.TotalAmount);
            OnPropertyChanged(nameof(HasBatchNo));
            return Task.CompletedTask;
        }

        /// <summary>单张收款模板预览（收款流水号即本笔流水号）。</summary>
        private void ApplySingleReceipt(PaymentDto payment, PaymentBillRow bill, decimal amount)
        {
            BatchNoText = payment == null ? string.Empty : (payment.BatchNo ?? string.Empty);
            // CHG-v1.1.0-20：优先用收款前捕获的缴款人，回落本次账单自身口径
            ReceiptPayeeText = !string.IsNullOrWhiteSpace(_lastPaidPayeeName)
                ? _lastPaidPayeeName
                : (bill == null ? "—" : PayeeName(bill.Dto.OwnerName, bill.Dto.PayerName));
            ReceiptItemText = bill == null ? "—" : bill.Dto.ChargeItemName + " " + bill.Dto.CyclePeriod +
                (amount < bill.UnpaidAmount ? "（部分缴）" : "");
            ReceiptMethodText = PayMethodText;
            ReceiptUnitText = "安怡物业服务中心";
            ReceiptAmountLowerText = "¥" + amount.ToString("N2");
            ReceiptAmountCapitalText = ToChineseCapital(amount);
            OnPropertyChanged(nameof(HasBatchNo));
        }

        /// <summary>
        /// CHG-v1.1.0-14：导出「收据打印模板」（PDF）到本机。
        /// 口径：收据号已下线；模板以收款流水号 + 逐项收款明细（缴费对象/收费项目/账单期间/账单号/金额）呈现，
        /// 统一收款时把同批每张账单逐行写清，便于打印核对与留档。
        /// </summary>
        private async Task ExportReceiptTemplateAsync()
        {
            var items = _lastPaidItems.Count > 0
                ? _lastPaidItems
                : Bills.Where(x => x.IsChecked).Select(ToTemplateItem).ToList();
            if (items.Count == 0)
            {
                ErrorText = "请先完成收款（或勾选待缴账单）后再导出收据模板";
                return;
            }

            decimal total = items.Sum(x => x.Amount);
            var request = new ReceiptTemplateRequest
            {
                // CHG-v1.1.0-20：本次收款上下文优先（收款后选中态可能已切换到别的缴费对象）
                PayeeName = ResolveExportPayeeName(),
                HandlerName = EffectiveHandlerName,
                PayMethod = PayMethodText,
                PaidAt = DateTime.Now,
                Remark = Remark,
                // 优先使用最近一次收款时捕获的流水号（与收支明细流水「关联单据」同源）
                BatchNo = string.IsNullOrEmpty(_lastPaidBatchNo) ? BatchNoText : _lastPaidBatchNo,
                // CHG-v1.1.0-19/20：自定义缴费对象（缴款人＝缴费对象）时隐藏「缴费对象」列，避免同一名称重复两列
                HideObjectColumn = IsExportCustomPayer(),
                Items = items
            };

            await RunAsync(async () =>
            {
                ReportLogDto log = await Api.ExportReceiptTemplateAsync(request);
                if (log == null || log.Id <= 0)
                {
                    throw new InvalidOperationException("收据模板导出失败：服务端未生成导出记录");
                }
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "导出收据打印模板",
                    Filter = "PDF 文件|*.pdf",
                    FileName = "收款收据_" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".pdf"
                };
                if (dialog.ShowDialog() != true)
                {
                    return;
                }
                await Api.DownloadReportFileAsync(log.Id, dialog.FileName);
                ExportedFilePath = dialog.FileName;
            }, null);

            if (!string.IsNullOrEmpty(ExportedFilePath))
            {
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + "收据打印模板已导出：" + ExportedFilePath +
                    "（共 " + items.Count + " 笔，合计 ¥" + total.ToString("N2") + "）";
            }
        }

        /// <summary>
        /// CHG-v1.2.0-31：应缴明细「批量删除已结清记录」——**归档语义**。
        /// 背景（负责人 2026-09-22）：已结清记录会长期累积，用户需要清理列表；
        /// 但直接删除账单会连带影响收款记录、财务报表、收支明细流水与业主档案缴费概况，与负责人口径冲突。
        /// 口径：只把当前缴费对象名下**已结清**的账单从「应缴明细」列表移除，
        /// 账单本身与全部资金记录、业主档案统计**完全不变**；未结清记录一律不可删除。
        /// </summary>
        private void RequestArchiveSettled()
        {
            if (_selectedProperty == null)
            {
                ErrorText = "请先在左侧选择缴费对象";
                return;
            }
            var settled = Bills
                .Where(x => x.Dto != null && x.UnpaidAmount <= 0 && x.Dto.Status != BillStatus.Draft)
                .ToList();
            if (settled.Count == 0)
            {
                ErrorText = "当前应缴明细没有已结清记录，无需清理";
                StatusText = string.Empty;
                return;
            }

            _archiveBillIds = settled.Select(x => x.Dto.Id).ToList();
            string preview = string.Join("、", settled.Take(8).Select(x => x.NoText));
            if (settled.Count > 8) { preview += " 等 " + settled.Count + " 条"; }
            ArchiveConfirmText =
                "将清理（删除）" + settled.Count + " 条已结清记录：" + preview + "\n\n" +
                "说明：只从「应缴明细」列表移除，账单本身、收款记录、退款记录、财务报表、收支明细流水、" +
                "业主档案缴费概况均不受影响；未结清的记录不会被删除。\n" +
                "建议先「导出应缴明细 PDF」归档留存，再执行清理。";
            ErrorText = string.Empty;
            IsArchiveConfirmVisible = true;
        }

        /// <summary>CHG-v1.2.0-31：确认清理已结清记录（服务端逐条校验，未结清记录会被拒绝并回报原因）。</summary>
        private async Task ConfirmArchiveSettledAsync()
        {
            var ids = _archiveBillIds;
            IsArchiveConfirmVisible = false;
            _archiveBillIds = null;
            if (ids == null || ids.Count == 0) { return; }

            BillArchiveResultDto result = null;
            await RunAsync(async () =>
            {
                result = await Api.ArchiveSettledBillsAsync(
                    new SettledBillArchiveRequest { BillIds = ids });

                // v2.3.1：对象候选和应缴明细同步刷新，并等待明细替换完成。
                await LoadPropertyPageAsync(1, true, true);

                RaiseDataChanged();   // 与收款同一口径：通知外层刷新顶部铃铛待办数
            }, null);

            // RunAsync 结束会把 StatusText 复位，故结果提示在动作之后回写（与收据模板导出口径一致）
            string message = result == null || string.IsNullOrWhiteSpace(result.Message)
                ? "已清理 " + ids.Count + " 条已结清记录（仅从应缴明细移除，账单与收款、财务、流水记录均保留）"
                : result.Message;
            StatusText = DateTime.Now.ToString("HH:mm:ss ") + message;
            if (result != null && result.SkippedCount > 0 && result.SkippedItems != null)
            {
                ErrorText = string.Join("；", result.SkippedItems);
            }
        }

        /// <summary>
        /// CHG-v1.2.0-32：导出「应缴明细」PDF（服务端渲染 + 导出留痕，再由客户端另存到本机）。
        /// 用途：用户清理（删除）已结清记录之前先导出归档 —— 既留住历史、又能压缩列表长度。
        /// 口径 = 当前缴费对象的全部应缴明细（含已结清），与表格所见一致。
        /// </summary>
        private async Task ExportArrearDetailsAsync()
        {
            if (_selectedProperty == null)
            {
                ErrorText = "请先在左侧选择缴费对象";
                return;
            }
            if (Bills.Count == 0)
            {
                ErrorText = "当前缴费对象没有应缴明细记录，无需导出";
                StatusText = string.Empty;
                return;
            }

            PropertyPaymentOption option = _selectedProperty;
            string payer = PayeeName(option.OwnerName, option.PayerName);
            decimal totalAmount = Bills.Sum(x => x.Dto.Amount);
            decimal totalUnpaid = Bills.Sum(x => x.UnpaidAmount);
            int count = Bills.Count;
            string savedPath = null;
            int generatedLogId = 0;

            await RunAsync(async () =>
            {
                ReportLogDto log = await Api.ExportArrearDetailsPdfAsync(new ArrearDetailExportRequest
                {
                    PayerOwnerId = option.PayerOwnerId,
                    PayerName = option.PayerName,
                    // 与应缴明细取数同口径：无缴费人时才退化为按对象取
                    OwnerId = !option.PayerOwnerId.HasValue && string.IsNullOrEmpty(option.PayerName) &&
                              option.FallbackObjectKind == 2 ? (int?)option.FallbackObjectId : null,
                    PropertyId = !option.PayerOwnerId.HasValue && string.IsNullOrEmpty(option.PayerName) &&
                                 option.FallbackObjectKind != 2 ? (int?)option.FallbackObjectId : null,
                    PayerDisplay = payer
                });
                if (log == null || log.Id <= 0)
                {
                    throw new InvalidOperationException("PDF 导出失败：服务端未生成导出记录");
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "保存应缴明细（PDF）",
                    Filter = "PDF 文件|*.pdf",
                    FileName = "应缴明细_" + SafeFileNamePart(payer) + "_" +
                               DateTime.Now.ToString("yyyyMMddHHmm") + ".pdf"
                };
                if (dialog.ShowDialog() != true)
                {
                    generatedLogId = log.Id;
                    return;
                }

                await Api.DownloadReportFileAsync(log.Id, dialog.FileName);
                savedPath = dialog.FileName;
                System.Windows.MessageBox.Show(
                    "应缴明细已导出到：\n" + dialog.FileName + "\n\n导出件可作为清理已结清记录前的归档留存。",
                    "导出成功", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            }, null);

            // RunAsync 结束会把 StatusText 复位，故结果提示在动作之后回写
            if (!string.IsNullOrEmpty(savedPath))
            {
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + "应缴明细已导出：" + savedPath +
                    "（共 " + count + " 笔，应收 ¥" + totalAmount.ToString("N2") +
                    "，未收 ¥" + totalUnpaid.ToString("N2") + "）";
            }
            else if (generatedLogId > 0)
            {
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + "PDF 已在服务端生成（导出日志 " + generatedLogId +
                    "），未另存到本机";
            }
        }

        /// <summary>文件名安全片段（去掉 Windows 非法字符，空则回落「缴费对象」）。</summary>
        private static string SafeFileNamePart(string text)
        {
            string value = (text ?? string.Empty).Trim();
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
            {
                value = value.Replace(c, '_');
            }
            return value.Length == 0 ? "缴费对象" : value;
        }

        /// <summary>金额转中文大写（HP-58 收据字段，T4F-3-1）。</summary>
        public static string ToChineseCapital(decimal amount)
        {
            if (amount <= 0) { return "零元整"; }
            string[] digits = { "零", "壹", "贰", "叁", "肆", "伍", "陆", "柒", "捌", "玖" };
            string[] intUnits = { "", "拾", "佰", "仟", "万", "拾", "佰", "仟", "亿", "拾", "佰", "仟", "万亿" };

            long yuan = (long)Math.Floor(amount);
            int jiao = (int)((long)Math.Floor(amount * 10m) % 10);
            int fen = (int)((long)Math.Floor(amount * 100m) % 10);

            var sb = new StringBuilder();
            if (yuan == 0)
            {
                sb.Append("零");
            }
            else
            {
                string s = yuan.ToString();
                int len = s.Length;
                bool zero = false;
                for (int i = 0; i < len; i++)
                {
                    int digit = s[i] - '0';
                    int pos = len - i - 1;
                    if (digit == 0)
                    {
                        if (pos == 4 || pos == 8 || pos == 12)
                        {
                            sb.Append(intUnits[pos]);
                        }
                        else
                        {
                            zero = true;
                        }
                    }
                    else
                    {
                        if (zero)
                        {
                            sb.Append("零");
                            zero = false;
                        }
                        sb.Append(digits[digit]);
                        sb.Append(intUnits[pos]);
                    }
                }
            }
            sb.Append("元");

            if (jiao == 0 && fen == 0)
            {
                sb.Append("整");
            }
            else
            {
                if (jiao > 0)
                {
                    sb.Append(digits[jiao]).Append("角");
                }
                else if (fen > 0)
                {
                    sb.Append("零");
                }
                if (fen > 0)
                {
                    sb.Append(digits[fen]).Append("分");
                }
            }
            return sb.ToString();
        }
    }
}
