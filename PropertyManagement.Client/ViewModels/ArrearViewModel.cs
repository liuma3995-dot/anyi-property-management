using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PropertyManagement.Client.Services;
using PropertyManagement.Contract.Common;
using PropertyManagement.Contract.Enums;
using PropertyManagement.Contract.Finance;

namespace PropertyManagement.Client.ViewModels
{
    /// <summary>
    /// 已移出欠费台账的记录行（CHG-v1.1.2-03）。
    /// 语义：账单本身仍在（账单工作台/收款登记/退款/报表/流水一切不变），只是不在欠费台账列表；
    /// 点「恢复台账」即让它重新出现在台账里。
    /// </summary>
    public class ArrearDismissRow
    {
        public ArrearDismissDto Dto { get; set; }

        private bool _areAmountsVisible;
        public bool AreAmountsVisible
        {
            get { return _areAmountsVisible; }
            set
            {
                if (_areAmountsVisible == value) { return; }
                _areAmountsVisible = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(AmountText)));
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

        public string PropertyText { get { return string.IsNullOrEmpty(Dto.PropertyNo) ? "—" : Dto.PropertyNo; } }

        public string OwnerText { get { return string.IsNullOrEmpty(Dto.OwnerName) ? "—（空置）" : Dto.OwnerName; } }

        public string ChargeItemText { get { return string.IsNullOrEmpty(Dto.ChargeItemName) ? "—" : Dto.ChargeItemName; } }

        public string AmountText
        {
            get
            {
                string text = "¥" + Dto.ArrearAmount.ToString("N2");
                return AreAmountsVisible ? text : DashboardViewModel.MaskCurrencyAmounts(text);
            }
        }

        public string ReasonText { get { return string.IsNullOrEmpty(Dto.Reason) ? "—" : Dto.Reason; } }

        public string OperatorText { get { return string.IsNullOrEmpty(Dto.Operator) ? "—" : Dto.Operator; } }

        public string CreatedText { get { return Dto.CreatedAt.ToString("yyyy-MM-dd HH:mm"); } }
    }

    /// <summary>欠费台账行（PG-FIN-06，UC-FIN-007，账龄>90 天标红；操作按催缴状态派生 T4F-6-1）。</summary>
    public class ArrearRow : ObservableObject, IFocusableRow
    {
        private bool _isChecked;
        private bool _areAmountsVisible;
        public ArrearDto Dto { get; set; }
        /// <summary>批量选择标记。</summary>
        public bool IsChecked { get { return _isChecked; } set { SetProperty(ref _isChecked, value); } }

        public string PropertyNo { get { return Dto.PropertyNo ?? "—"; } }

        /// <summary>
        /// 业主名。为空时按缴费对象类型区分文案（CHG-v1.2.0-27）：
        /// 房产账单 → 「—（空置）」；车位/业主直缴/自定义缴费对象 → 「—」（不再把广告商等外部对象误标成空置房产）。
        /// </summary>
        public string OwnerName
        {
            get
            {
                if (!string.IsNullOrEmpty(Dto.OwnerName)) { return Dto.OwnerName; }
                return string.Equals(Dto.ObjectKind, "property", StringComparison.Ordinal) ? "—（空置）" : "—";
            }
        }

        public string ChargeItemName { get { return Dto.ChargeItemName ?? "—"; } }

        /// <summary>
        /// 欠费期间 —— CHG-v1.1.2-54：直接引用账单真实账期（与收款登记 / 账单工作台同源）。
        /// 原实现按到期日倒推一个月推算，按月账单看似正确，按年 / 一次性账单会显示错误区间。
        /// 同年账期压缩为「yyyy-MM-dd~MM-dd」，避免台账列宽（120px）把结束日期裁掉。
        /// </summary>
        public string PeriodText
        {
            get
            {
                string start = (Dto.CycleStart ?? string.Empty).Trim();
                string end = (Dto.CycleEnd ?? string.Empty).Trim();
                if (start.Length == 0 && end.Length == 0) { return "—"; }
                if (start.Length == 0) { return end; }
                if (end.Length == 0) { return start; }
                if (start.Length >= 10 && end.Length >= 10 && start.Substring(0, 4) == end.Substring(0, 4))
                {
                    return start + "~" + end.Substring(5);
                }
                return start + "~" + end;
            }
        }

        /// <summary>完整账期（悬停提示，不压缩）。</summary>
        public string PeriodFullText
        {
            get
            {
                string start = (Dto.CycleStart ?? string.Empty).Trim();
                string end = (Dto.CycleEnd ?? string.Empty).Trim();
                if (start.Length == 0 && end.Length == 0) { return "该账单未关联计费周期"; }
                return start + " ~ " + end;
            }
        }

        public bool AreAmountsVisible
        {
            get { return _areAmountsVisible; }
            set
            {
                if (SetProperty(ref _areAmountsVisible, value)) { OnPropertyChanged(nameof(AmountText)); }
            }
        }

        public string AmountText
        {
            get
            {
                string text = "¥" + Dto.ArrearAmount.ToString("N2");
                return AreAmountsVisible ? text : DashboardViewModel.MaskCurrencyAmounts(text);
            }
        }

        public string EarliestDueText { get { return Dto.DueAt.ToString("yyyy-MM-dd"); } }

        public string AgingText { get { return Dto.AgingDays + " 天"; } }

        /// <summary>
        /// CHG-v1.4.1-13（负责人 2026-10-10 第 4 轮）：从仪表盘待办跳转过来时**定位到的那一行**标记
        /// —— 由台账页样式渲染高亮（配合 DataGrid 选中与滚动到可视区）。
        /// </summary>
        public bool IsHighlighted
        {
            get { return _isHighlighted; }
            set { if (SetProperty(ref _isHighlighted, value)) { } }
        }
        private bool _isHighlighted;

        /// <summary>账龄 > 90 天标红（D4-5 验收标准）。</summary>
        public bool IsOverdue { get { return Dto.AgingDays > 90; } }

        public Brush AgingBrush { get { return IsOverdue ? DangerBrush : TextBrush; } }

        public Brush AgingBg { get { return IsOverdue ? DangerBg : TextBg; } }

        /// <summary>
        /// CHG-v1.2.0-24：账单「状态」列 —— 逾期 / 部分缴 / 待缴。
        /// 逾期口径由服务端在查询前统一落库（MarkOverdue：到期日之后**超过 1 天**才算逾期），
        /// 台账页原来没有状态列，负责人反馈「逾期 5 天仍看不到逾期」，现按账单状态如实展示。
        /// </summary>
        public string StatusText
        {
            get
            {
                switch (Dto.Status)
                {
                    case 2: return "逾期";
                    case 1: return "部分缴";
                    default: return "待缴";
                }
            }
        }

        public Brush StatusBrush
        {
            get
            {
                switch (Dto.Status)
                {
                    case 2: return DangerBrush;
                    case 1: return WarnBrush;
                    default: return TextBrush;
                }
            }
        }

        public Brush StatusBg
        {
            get
            {
                switch (Dto.Status)
                {
                    case 2: return DangerBg;
                    case 1: return WarnBg;
                    default: return TextBg;
                }
            }
        }

        public string BuildingText { get { return string.IsNullOrEmpty(Dto.BuildingNo) ? "—" : Dto.BuildingNo; } }

        /// <summary>
        /// CHG-v1.2.0-27：「楼栋/房号」列 —— 房产账单取本房产；车位 / 业主直缴账单按业主-房产关系回查主房产
        /// （口径同「收支明细流水」的「楼栋/房号/单元」列：`1号楼/1单元/101`）。
        /// </summary>
        public string BuildingPathText
        {
            get { return string.IsNullOrEmpty(Dto.BuildingPath) ? "—" : Dto.BuildingPath; }
        }

        /// <summary>催缴状态（T4F-6-1：待催缴/已短信催缴/已电话催缴/已函件催缴/已上门催缴/已微信催缴/免催缴）。</summary>
        public string RemindText
        {
            get
            {
                if (string.IsNullOrEmpty(Dto.RemindChannel)) { return "待催缴"; }
                if (Dto.RemindChannel == "免催缴") { return "免催缴"; }
                return "已" + Dto.RemindChannel + "催缴";
            }
        }

        public Brush RemindBrush { get { return IsFreeRemind ? NeutralBrush : (IsPending ? WarnBrush : OkBrush); } }

        public Brush RemindBg { get { return IsFreeRemind ? NeutralBg : (IsPending ? WarnBg : OkBg); } }

        /// <summary>免催缴（不展示催缴/收款，仅备注）。</summary>
        public bool IsFreeRemind { get { return Dto.RemindChannel == "免催缴"; } }

        public bool IsPending { get { return string.IsNullOrEmpty(Dto.RemindChannel); } }

        /// <summary>
        /// CHG-v1.4.0-20（负责人 2026-10-08 第 2 轮反馈「点了催缴后按钮文字会跟着渠道变」）：
        /// 行内只保留一个**文字固定为「催缴」**的入口 —— 渠道在选择弹窗里决定，按钮本身不再随渠道改名
        /// （原实现按渠道把按钮换成 上门/法务/备注，用户找不到固定入口）。
        /// 催缴入口对全部在账记录可用（含已催缴、免催缴），重复催缴即再记一条留痕。
        /// </summary>
        public bool CanRemind { get { return true; } }

        /// <summary>
        /// CHG-v1.4.0-14：最近一次催缴备注（与渠道解耦，单独展示 / 导出）。
        /// </summary>
        public string RemindNoteText
        {
            get { return string.IsNullOrWhiteSpace(Dto.RemindNote) ? "—" : Dto.RemindNote.Trim(); }
        }

        /// <summary>是否有催缴备注（用于列内强调与悬停提示）。</summary>
        public bool HasRemindNote { get { return !string.IsNullOrWhiteSpace(Dto.RemindNote); } }

        public bool CanCollect { get { return !IsFreeRemind; } }

        private static readonly Brush DangerBrush = Br("#D64545");
        private static readonly Brush DangerBg = Br("#FDECEC");
        private static readonly Brush TextBrush = Br("#344054");
        private static readonly Brush TextBg = Br("#F1F3F7");
        private static readonly Brush OkBrush = Br("#12805C");
        private static readonly Brush OkBg = Br("#E8F7F1");
        private static readonly Brush WarnBrush = Br("#B76E00");
        private static readonly Brush WarnBg = Br("#FFF5DC");
        private static readonly Brush NeutralBrush = Br("#667085");
        private static readonly Brush NeutralBg = Br("#EEF0F4");

        private static Brush Br(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }
    }

    /// <summary>欠费台账页（PG-FIN-06，UC-FIN-007：台账 + 催缴渠道留痕 + 楼栋/账龄/催缴状态筛选）。</summary>
    public class ArrearViewModel : FinancePageViewModel, IFocusTargetHost
    {
        private string _totalText = "¥0";
        private string _totalSubText = "涉及 0 户";
        private string _bucket1Text = "¥0";
        private string _bucket2Text = "¥0";
        private string _bucket3Text = "¥0";
        private string _bucket3SubText = "0 户";
        private ArrearRow _selectedArrear;
        private bool _isRemindVisible;
        private int _remindChannel;
        private string _remindNote = string.Empty;
        private string _keyword = string.Empty;
        private int _buildingFilter;
        private int _agingFilter;
        private int _remindStateFilter;
        private bool _isConfirmVisible;
        private ArrearRow _confirmRow;
        private bool _isBatchConfirmVisible;
        private string _batchConfirmMessage = string.Empty;
        private List<ArrearRow> _batchRows;
        private bool _isSelectAll;
        private bool _isDismissedVisible;
        private bool _areAmountsVisible;
        private readonly Action<bool> _amountVisibilityChanged;
        /// <summary>CHG-v1.4.1-13：待定位的欠费账单 id（仪表盘待办跳转进来时设置，定位完成后清零）。</summary>
        private int _pendingFocusBillId;

        /// <summary>
        /// CHG-v1.4.1-13：请台账页把指定行滚动到可视区（视图订阅；VM 不直接持有控件）。
        /// CHG-v1.4.1-14：统一为 <see cref="IFocusTargetHost"/>，与设备到期提醒 / 纠纷列表共用同一适配器。
        /// </summary>
        public event Action<object> FocusRowRequested;

        private static readonly string[] Channels = { "短信", "电话", "函件", "上门", "微信", "法务", "免催缴" };

        /// <summary>
        /// CHG-v1.4.0-09：注入「跳转收款登记」回调（沿用 BillWorkbenchViewModel / OwnerRelationViewModel
        /// 的导航注入模式）—— 行内「收款」由占位提示改为真实跳转并预置缴费对象。
        /// </summary>
        private readonly Action<string> _openPaymentEntry;

        public ArrearViewModel(IApiClient api, Action<string> openPaymentEntry = null,
            bool initialAmountsVisible = false, Action<bool> amountVisibilityChanged = null) : base(api)
        {
            _openPaymentEntry = openPaymentEntry;
            _areAmountsVisible = initialAmountsVisible;
            _amountVisibilityChanged = amountVisibilityChanged;
            ToggleAmountVisibilityCommand = new RelayCommand(() => AreAmountsVisible = !AreAmountsVisible);
            // CHG-v1.4.0-20：行内只保留固定文字的「催缴」入口（渠道在弹窗里选），
            // 原先按渠道派生的 上门/法务/备注 三个入口已下线。
            RemindCommand = new RelayCommand<ArrearRow>(row => OpenRemind(row));
            SubmitRemindCommand = new AsyncRelayCommand(SubmitRemindAsync);
            CloseRemindCommand = new RelayCommand(() => IsRemindVisible = false);
            SearchCommand = new AsyncRelayCommand(LoadAsync);
            DeleteCommand = new RelayCommand<ArrearRow>(RequestDelete);
            ConfirmDeleteCommand = new AsyncRelayCommand(ConfirmDeleteAsync);
            CancelDeleteCommand = new RelayCommand(() => { ConfirmRow = null; IsConfirmVisible = false; });
            BatchDeleteCommand = new RelayCommand(RequestBatchDelete);
            ConfirmBatchDeleteCommand = new AsyncRelayCommand(ConfirmBatchDeleteAsync);
            CancelBatchDeleteCommand = new RelayCommand(() => { IsBatchConfirmVisible = false; _batchRows = null; });
            OpenDismissedCommand = new AsyncRelayCommand(LoadDismissedAsync);
            CloseDismissedCommand = new RelayCommand(() => IsDismissedVisible = false);
            RestoreDismissedCommand = new AsyncRelayCommand<ArrearDismissRow>(RestoreDismissedAsync);
            // CHG-v1.4.0-04/-09：导出台账（Excel / PDF）与「收款」一键跳转收款登记
            ExportLedgerExcelCommand = new AsyncRelayCommand(() => ExportLedgerAsync(ExportFormat.Excel));
            ExportLedgerPdfCommand = new AsyncRelayCommand(() => ExportLedgerAsync(ExportFormat.Pdf));
            CollectCommand = new RelayCommand<ArrearRow>(Collect);
            // CHG-v2.0.0-03（负责人 2026-10-11 裁定 5.A）：输入即检索（300ms 防抖），
            // 回车与「搜索」按钮保留为兼容路径；检索口径由服务端受理（含组合词条）。
            _searchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _searchDebounce.Tick += (s, e) =>
            {
                _searchDebounce.Stop();
                _ = LoadAsync();
            };
            _ = LoadAsync();
        }

        private readonly DispatcherTimer _searchDebounce;

        public ObservableCollection<ArrearRow> Items { get; } = new ObservableCollection<ArrearRow>();

        public ObservableCollection<string> Buildings { get; } = new ObservableCollection<string> { "全部" };

        public string TotalText
        {
            get { return _areAmountsVisible ? _totalText : DashboardViewModel.MaskCurrencyAmounts(_totalText); }
            private set
            {
                if (SetProperty(ref _totalText, value)) { OnPropertyChanged(nameof(TotalText)); }
            }
        }

        public string TotalSubText { get { return _totalSubText; } private set { SetProperty(ref _totalSubText, value); } }

        public string Bucket1Text
        {
            get { return _areAmountsVisible ? _bucket1Text : DashboardViewModel.MaskCurrencyAmounts(_bucket1Text); }
            private set
            {
                if (SetProperty(ref _bucket1Text, value)) { OnPropertyChanged(nameof(Bucket1Text)); }
            }
        }

        public string Bucket2Text
        {
            get { return _areAmountsVisible ? _bucket2Text : DashboardViewModel.MaskCurrencyAmounts(_bucket2Text); }
            private set
            {
                if (SetProperty(ref _bucket2Text, value)) { OnPropertyChanged(nameof(Bucket2Text)); }
            }
        }

        public string Bucket3Text
        {
            get { return _areAmountsVisible ? _bucket3Text : DashboardViewModel.MaskCurrencyAmounts(_bucket3Text); }
            private set
            {
                if (SetProperty(ref _bucket3Text, value)) { OnPropertyChanged(nameof(Bucket3Text)); }
            }
        }

        public string Bucket3SubText { get { return _bucket3SubText; } private set { SetProperty(ref _bucket3SubText, value); } }

        public bool AreAmountsVisible
        {
            get { return _areAmountsVisible; }
            set
            {
                if (!SetProperty(ref _areAmountsVisible, value)) { return; }
                OnPropertyChanged(nameof(TotalText));
                OnPropertyChanged(nameof(Bucket1Text));
                OnPropertyChanged(nameof(Bucket2Text));
                OnPropertyChanged(nameof(Bucket3Text));
                OnPropertyChanged(nameof(RemindTargetText));
                OnPropertyChanged(nameof(AmountVisibilityText));
                OnPropertyChanged(nameof(AmountVisibilityTooltip));
                foreach (ArrearRow row in Items) { row.AreAmountsVisible = value; }
                foreach (ArrearDismissRow row in DismissedItems) { row.AreAmountsVisible = value; }
                if (_amountVisibilityChanged != null) { _amountVisibilityChanged(value); }
            }
        }

        public string AmountVisibilityText { get { return AreAmountsVisible ? "隐藏金额" : "显示金额"; } }
        public string AmountVisibilityTooltip { get { return AreAmountsVisible ? "隐藏欠费台账金额" : "显示欠费台账金额"; } }
        public IRelayCommand ToggleAmountVisibilityCommand { get; }

        public bool IsRemindVisible { get { return _isRemindVisible; } private set { SetProperty(ref _isRemindVisible, value); } }

        public bool IsConfirmVisible { get { return _isConfirmVisible; } private set { SetProperty(ref _isConfirmVisible, value); } }

        public ArrearRow ConfirmRow { get { return _confirmRow; } private set { SetProperty(ref _confirmRow, value); } }

        /// <summary>
        /// CHG-v2.0.0-03：搜索词改变即触发检索（300ms 防抖），不再要求用户按回车。
        /// 关键词（缴费对象 / 业主 / 楼栋 / 单元 / 房号，支持组合词条）由服务端受理。
        /// </summary>
        public string Keyword
        {
            get { return _keyword; }
            set
            {
                if (!SetProperty(ref _keyword, value)) { return; }
                if (_searchDebounce != null)
                {
                    _searchDebounce.Stop();
                    _searchDebounce.Start();
                }
            }
        }

        /// <summary>楼栋筛选（0=全部，T4F-6-1；变更即刷新）。</summary>
        public int BuildingFilter { get { return _buildingFilter; } set { if (SetProperty(ref _buildingFilter, value)) { _ = LoadAsync(); } } }

        /// <summary>账龄筛选（0=全部 1=1-30 2=31-90 3=&gt;90，T4F-6-1；变更即刷新）。</summary>
        public int AgingFilter { get { return _agingFilter; } set { if (SetProperty(ref _agingFilter, value)) { _ = LoadAsync(); } } }

        /// <summary>催缴状态筛选（0=全部 1=待催缴 2=已催缴 3=免催缴，T4F-6-1；变更即刷新）。</summary>
        public int RemindStateFilter { get { return _remindStateFilter; } set { if (SetProperty(ref _remindStateFilter, value)) { _ = LoadAsync(); } } }

        public ArrearRow SelectedArrear
        {
            get { return _selectedArrear; }
            set
            {
                if (!SetProperty(ref _selectedArrear, value)) { return; }
                OnPropertyChanged(nameof(RemindTargetText));
                // CHG-v1.4.1-14：用户改选其它行 → 清掉「刚定位」的浅黄底，
                // 该行背景回到主题的选中色（#E7EBF0），不再残留定位标记。
                // 注意：定位过程中（_pendingFocusBillId>0）不清，避免刚跳过来就丢掉高亮。
                if (_pendingFocusBillId <= 0 && value != null)
                {
                    ListRowFocus.ClearExcept(Items, value);
                }
            }
        }

        public int RemindChannel { get { return _remindChannel; } set { SetProperty(ref _remindChannel, value); } }

        public string RemindChannelText
        {
            get { return RemindChannel >= 0 && RemindChannel < Channels.Length ? Channels[RemindChannel] : "短信"; }
        }

        public string RemindNote { get { return _remindNote; } set { SetProperty(ref _remindNote, value); } }

        public string RemindTargetText
        {
            get
            {
                if (_selectedArrear == null) { return string.Empty; }
                string amount = "¥" + _selectedArrear.Dto.ArrearAmount.ToString("N2");
                if (!AreAmountsVisible) { amount = DashboardViewModel.MaskCurrencyAmounts(amount); }
                return _selectedArrear.PropertyNo + " · " + _selectedArrear.OwnerName + " · 欠费 " + amount;
            }
        }

        public IRelayCommand<ArrearRow> RemindCommand { get; }

        public IAsyncRelayCommand SubmitRemindCommand { get; }

        public IRelayCommand CloseRemindCommand { get; }

        public IAsyncRelayCommand SearchCommand { get; }

        public IRelayCommand<ArrearRow> DeleteCommand { get; }
        public IRelayCommand BatchDeleteCommand { get; }

        /// <summary>CHG-v1.1.2-03：打开「已移出台账」列表 / 关闭 / 恢复台账。</summary>
        public IAsyncRelayCommand OpenDismissedCommand { get; private set; }
        public IRelayCommand CloseDismissedCommand { get; private set; }
        public IAsyncRelayCommand<ArrearDismissRow> RestoreDismissedCommand { get; private set; }

        /// <summary>
        /// CHG-v1.4.0-04（负责人 2026-10-08 反馈「导出台账只有占位提示」）：
        /// 导出台账（Excel / PDF）—— 口径 = 页面当前筛选下的可见行（含合计），文件由服务端生成留痕。
        /// </summary>
        public IAsyncRelayCommand ExportLedgerExcelCommand { get; }
        public IAsyncRelayCommand ExportLedgerPdfCommand { get; }

        /// <summary>CHG-v1.4.0-09：行内「收款」→ 跳转收款登记并预置缴费对象（原为占位提示）。</summary>
        public IRelayCommand<ArrearRow> CollectCommand { get; }

        public bool IsDismissedVisible { get { return _isDismissedVisible; } private set { SetProperty(ref _isDismissedVisible, value); } }

        public ObservableCollection<ArrearDismissRow> DismissedItems { get; } = new ObservableCollection<ArrearDismissRow>();

        public IAsyncRelayCommand ConfirmDeleteCommand { get; }

        public IRelayCommand CancelDeleteCommand { get; }
        public IAsyncRelayCommand ConfirmBatchDeleteCommand { get; }
        public IRelayCommand CancelBatchDeleteCommand { get; }

        public bool IsBatchConfirmVisible { get { return _isBatchConfirmVisible; } private set { SetProperty(ref _isBatchConfirmVisible, value); } }
        public string BatchConfirmMessage { get { return _batchConfirmMessage; } private set { SetProperty(ref _batchConfirmMessage, value); } }

        /// <summary>全选：勾选/取消勾选当前列表全部行。</summary>
        public bool IsSelectAll
        {
            get { return _isSelectAll; }
            set
            {
                if (SetProperty(ref _isSelectAll, value))
                {
                    foreach (var r in Items) { r.IsChecked = value; }
                }
            }
        }

        public async Task LoadAsync()
        {
            await RunAsync(async () =>
            {
                // CHG-v2.0.0-03：关键词交给服务端（覆盖缴费对象 / 业主 / 楼栋 / 单元 / 房号 + 组合词条），
                // 否则台账首屏之外（>200 行）的记录永远搜不到。
                var page = await Api.QueryArrearsAsync(new BillQueryRequest
                {
                    ArrearsOnly = true,
                    PageIndex = 1,
                    PageSize = 200,
                    Keyword = string.IsNullOrWhiteSpace(Keyword) ? null : Keyword.Trim()
                });
                var source = page.Items.Where(x => x.BillId > 0).ToList();

                // T4R-6：楼栋下拉由全量台账派生（先建选项再做楼栋筛选，避免选项被截断）
                var buildingSet = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string b in source.Where(x => !string.IsNullOrWhiteSpace(x.BuildingNo)).Select(x => x.BuildingNo.Trim()))
                {
                    buildingSet.Add(b);
                }
                // T4R-6：就地同步楼栋下拉并保留当前选中；不可 Clear()（SelectedIndex 被重置为 -1 会导致选中的楼栋跳空、筛选失效）
                string currentBuilding = BuildingFilter > 0 && BuildingFilter < Buildings.Count ? Buildings[BuildingFilter] : "全部";
                for (int i = Buildings.Count - 1; i >= 0; i--)
                {
                    if (Buildings[i] != "全部" && !buildingSet.Contains(Buildings[i]))
                    {
                        Buildings.RemoveAt(i);
                    }
                }
                if (Buildings.Count == 0) { Buildings.Add("全部"); }
                else if (Buildings[0] != "全部") { Buildings.Insert(0, "全部"); }
                int insertPos = 1;
                foreach (string b in buildingSet)
                {
                    if (!Buildings.Contains(b))
                    {
                        if (insertPos >= Buildings.Count) { Buildings.Add(b); }
                        else { Buildings.Insert(insertPos, b); }
                    }
                    insertPos++;
                }
                int newFilter = string.IsNullOrEmpty(currentBuilding) ? 0 : Buildings.IndexOf(currentBuilding);
                if (newFilter < 0) { newFilter = 0; }
                if (BuildingFilter != newFilter)
                {
                    SetProperty(ref _buildingFilter, newFilter, nameof(BuildingFilter));
                }

                IEnumerable<ArrearDto> query = source;
                // CHG-v2.0.0-03：关键词过滤已上收到服务端（QueryArrears），此处不再本地过滤 ——
                // 本地过滤只能命中首屏 200 行，且无法支持「4栋2单元」这类组合词条。
                if (BuildingFilter > 0 && BuildingFilter < Buildings.Count)
                {
                    string building = Buildings[BuildingFilter];
                    query = query.Where(x => string.Equals(x.BuildingNo, building, StringComparison.OrdinalIgnoreCase));
                }
                if (AgingFilter == 1) { query = query.Where(x => x.AgingDays <= 30); }
                else if (AgingFilter == 2) { query = query.Where(x => x.AgingDays > 30 && x.AgingDays <= 90); }
                else if (AgingFilter == 3) { query = query.Where(x => x.AgingDays > 90); }
                if (RemindStateFilter == 1) { query = query.Where(x => string.IsNullOrEmpty(x.RemindChannel)); }
                else if (RemindStateFilter == 2) { query = query.Where(x => !string.IsNullOrEmpty(x.RemindChannel) && x.RemindChannel != "免催缴"); }
                else if (RemindStateFilter == 3) { query = query.Where(x => x.RemindChannel == "免催缴"); }
                var list = query.ToList();

                Items.Clear();
                foreach (var dto in list.OrderBy(x => x.AgingDays))
                {
                    Items.Add(new ArrearRow { Dto = dto, AreAmountsVisible = AreAmountsVisible });
                }
                _isSelectAll = false;
                OnPropertyChanged(nameof(IsSelectAll));

                TotalText = "¥" + list.Sum(x => x.ArrearAmount).ToString("N0");
                TotalSubText = "涉及 " + HouseholdCount(list) + " 户";
                Bucket1Text = "¥" + list.Where(x => x.AgingDays <= 30).Sum(x => x.ArrearAmount).ToString("N0");
                Bucket2Text = "¥" + list.Where(x => x.AgingDays > 30 && x.AgingDays <= 90).Sum(x => x.ArrearAmount).ToString("N0");
                var overdue = list.Where(x => x.AgingDays > 90).ToList();
                Bucket3Text = "¥" + overdue.Sum(x => x.ArrearAmount).ToString("N0");
                Bucket3SubText = HouseholdCount(overdue) + " 户";

                // CHG-v1.4.1-13：若本次是从仪表盘待办跳转而来，加载完成后自动定位到目标行
                // （构造时那次加载与本方法可能交错完成，因此在**每次加载后**都重新应用一次）
                if (_pendingFocusBillId > 0) { ApplyPendingFocus(); }
            }, "欠费台账已加载");
        }

        /// <summary>
        /// CHG-v1.4.1-13（负责人 2026-10-10 第 4 轮「待办点击未定位到指定行」）：
        /// 从仪表盘待办/待办中心跳转过来时定位到指定欠费记录 ——
        /// 先清掉可能把目标行筛掉的筛选条件 → 重新加载 → 按 BillId 命中 → 选中 + 高亮 + 滚动到可视区。
        /// 目标不在当前台账（已缴清 / 已移出台账 / 超出首屏 200 行）时给出可读提示，不静默。
        /// </summary>
        public async Task FocusBillAsync(int billId)
        {
            if (billId <= 0) { return; }
            _pendingFocusBillId = billId;

            // 复用页面内筛选时可能把目标行筛掉 → 复位筛选（页面新打开时本就是默认值，无副作用）
            if (!string.IsNullOrEmpty(_keyword))
            {
                _keyword = string.Empty;
                OnPropertyChanged(nameof(Keyword));
            }
            if (_buildingFilter != 0)
            {
                _buildingFilter = 0;
                OnPropertyChanged(nameof(BuildingFilter));
            }
            if (_agingFilter != 0)
            {
                _agingFilter = 0;
                OnPropertyChanged(nameof(AgingFilter));
            }
            if (_remindStateFilter != 0)
            {
                _remindStateFilter = 0;
                OnPropertyChanged(nameof(RemindStateFilter));
            }

            await LoadAsync();
            ArrearRow row = ApplyPendingFocus();
            if (row == null)
            {
                // 构造时那次加载可能后完成并重建了列表 → 等一拍再应用一次
                await Task.Delay(150);
                row = ApplyPendingFocus();
            }

            if (row == null)
            {
                _pendingFocusBillId = 0;
                StatusText = "未在欠费台账中找到该待办对应的记录（可能已缴清、已被移出台账或超出当前台账首屏 200 条）";
                return;
            }

            _pendingFocusBillId = 0;   // 定位完成 → 后续刷新不再自动跳转，避免打扰用户
            StatusText = DateTime.Now.ToString("HH:mm:ss ") + "已定位待办记录：" + row.PropertyNo + " · " +
                         row.OwnerName + " · " + row.Dto.ChargeItemName + " · 欠费 ¥" +
                         row.Dto.ArrearAmount.ToString("N2");
        }

        /// <summary>把当前待定位目标应用到列表（命中则选中 + 高亮 + 通知视图滚动）；返回命中的行。</summary>
        private ArrearRow ApplyPendingFocus()
        {
            if (_pendingFocusBillId <= 0) { return null; }
            // 命中即高亮；旧高亮由公共逻辑清掉（CHG-v1.4.1-14）
            ArrearRow row = ListRowFocus.Apply(Items,
                x => x.Dto != null && x.Dto.BillId == _pendingFocusBillId);
            if (row == null) { return null; }

            SelectedArrear = row;
            Action<object> handler = FocusRowRequested;
            if (handler != null) { handler(row); }
            return row;
        }

        /// <summary>
        /// 涉及户数按**缴费对象身份**去重（避免同一对象多笔欠费被重复计入）。
        /// CHG-v1.4.1-07（负责人 2026-10-10）：身份键改由服务端下发（<see cref="ArrearDto.HouseholdKey"/>）——
        /// 原前端拼「楼栋-房号」漏「单元」（同楼栋同房号不同单元被并成一户），
        /// 且业主直缴账单的房号位是常量「业主直缴」，会把同楼栋的两位业主并成一户。
        /// </summary>
        private static int HouseholdCount(IEnumerable<ArrearDto> rows)
        {
            return HouseholdCountCore(rows);
        }

        /// <summary>
        /// CHG-v1.4.0-04（负责人 2026-10-08 反馈「导出台账只有占位提示」）：导出台账（Excel / PDF）。
        /// 口径：把**页面当前筛选后的可见行**主键交给服务端，服务端按主键回查台账行（金额/账龄/状态取库内值），
        /// 因此导出与页面一致；文件由服务端生成（写 t_report_log 留痕）后再另存到用户指定路径。
        /// </summary>
        private async Task ExportLedgerAsync(ExportFormat format)
        {
            await RunAsync(async () =>
            {
                string type = format == ExportFormat.Excel ? "Excel" : "PDF";
                List<int> billIds = Items
                    .Where(x => x.Dto != null && x.Dto.BillId > 0)
                    .Select(x => x.Dto.BillId)
                    .Distinct()
                    .ToList();
                if (billIds.Count == 0)
                {
                    throw new InvalidOperationException("当前筛选下没有可导出的欠费记录");
                }

                ReportLogDto log = await Api.ExportArrearsLedgerAsync(new ArrearExportRequest
                {
                    Format = format,
                    BillIds = billIds
                });
                if (log == null || log.Id <= 0)
                {
                    throw new InvalidOperationException(type + " 导出失败：服务端未生成导出记录");
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "保存欠费台账（" + type + "）",
                    Filter = format == ExportFormat.Excel ? "Excel 文件|*.xlsx" : "PDF 文件|*.pdf",
                    FileName = "欠费台账_" + DateTime.Now.ToString("yyyyMMddHHmm") +
                               (format == ExportFormat.Excel ? ".xlsx" : ".pdf")
                };
                if (dialog.ShowDialog() != true)
                {
                    StatusText = DateTime.Now.ToString("HH:mm:ss ") + type +
                                 " 已在服务端生成（导出日志 " + log.Id + "），未另存到本机";
                    return;
                }

                await Api.DownloadReportFileAsync(log.Id, dialog.FileName);
                StatusText = DateTime.Now.ToString("HH:mm:ss ") + type + " 台账已导出：" + dialog.FileName +
                             "（" + billIds.Count + " 条，含合计）";
                System.Windows.MessageBox.Show(type + " 欠费台账已导出到：" + dialog.FileName, "导出成功",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            }, null);
        }

        /// <summary>
        /// CHG-v1.4.0-09：行内「收款」→ 跳到「收款登记」并预置缴费对象（原实现只弹提示不让跳）。
        /// 关键字优先取「楼栋/单元/房号」（收款登记按地址可检索）—— 同名业主也能唯一命中；
        /// 无地址时回落业主姓名，再回落缴费对象编号。
        /// </summary>
        private void Collect(ArrearRow row)
        {
            if (row == null || row.Dto == null) { return; }
            if (_openPaymentEntry == null)
            {
                ErrorText = "请手动切换到「收款登记」页办理收款";
                return;
            }
            string keyword = BuildPaymentKeyword(row.Dto);
            _openPaymentEntry(keyword);
        }

        private static string BuildPaymentKeyword(ArrearDto dto)
        {
            if (dto == null) { return string.Empty; }
            string path = (dto.BuildingPath ?? string.Empty).Trim();
            if (path.Length > 0) { return path; }
            string owner = (dto.OwnerName ?? string.Empty).Trim();
            if (owner.Length > 0) { return owner; }
            return (dto.PropertyNo ?? string.Empty).Trim();
        }

        private static int HouseholdCountCore(IEnumerable<ArrearDto> rows)
        {
            return (rows ?? Enumerable.Empty<ArrearDto>())
                .Select(HouseholdKeyOf)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
        }

        /// <summary>
        /// CHG-v1.4.1-07：优先用服务端下发的缴费对象身份键；老服务端未下发时回落原「楼栋-房号」文本
        /// （显示口径不变，只是少了「单元」这一维，属于降级而非崩溃）。
        /// </summary>
        private static string HouseholdKeyOf(ArrearDto row)
        {
            if (row == null) { return string.Empty; }
            if (!string.IsNullOrWhiteSpace(row.HouseholdKey)) { return row.HouseholdKey.Trim(); }
            return string.IsNullOrEmpty(row.BuildingNo)
                ? (row.PropertyNo ?? string.Empty)
                : row.BuildingNo + "-" + (row.PropertyNo ?? string.Empty);
        }

        /// <summary>
        /// CHG-v1.4.0-14/-20：打开催缴登记弹窗 —— 渠道与备注都按该行**最近一次催缴记录**预填
        /// （可修改后再提交，形成新的一条留痕），不再按渠道改写按钮。
        /// </summary>
        private void OpenRemind(ArrearRow row)
        {
            if (row == null) { return; }
            SelectedArrear = row;
            int index = Array.IndexOf(Channels, row.Dto.RemindChannel ?? string.Empty);
            RemindChannel = index >= 0 ? index : 0;
            RemindNote = row.Dto.RemindNote ?? string.Empty;
            OnPropertyChanged(nameof(RemindTargetText));
            IsRemindVisible = true;
        }

        private async Task SubmitRemindAsync()
        {
            if (_selectedArrear == null)
            {
                ErrorText = "请选择欠费记录";
                return;
            }

            await RunAsync(async () =>
            {
                await Api.RecordRemindAsync(new ArrearRemindRequest
                {
                    BillId = _selectedArrear.Dto.BillId,
                    Channel = RemindChannelText,
                    Note = RemindNote.Trim()
                });
                IsRemindVisible = false;
                await LoadAsync();
            }, "催缴记录已生成（渠道：" + RemindChannelText + "）");
        }

        /// <summary>
        /// 移出台账（CHG-v1.1.2-03，负责人 2026-09-19 裁定 A）：
        /// 只把该行移出欠费台账，不再软删账单 —— 账单工作台/收款登记/退款/报表/流水/业主档案一律不受影响。
        /// </summary>
        private void RequestDelete(ArrearRow row)
        {
            if (row == null) { return; }
            ConfirmRow = row;
            IsConfirmVisible = true;
        }

        private async Task ConfirmDeleteAsync()
        {
            ArrearRow row = ConfirmRow;
            if (row == null) { return; }
            await RunAsync(async () =>
            {
                await Api.DismissArrearsAsync(new ArrearDismissRequest
                {
                    BillIds = new List<int> { row.Dto.BillId },
                    Reason = "台账移出"
                });
                ConfirmRow = null;
                IsConfirmVisible = false;
                await LoadAsync();
            }, "已移出台账（账单与其它模块数据不变，可在「已移出记录」中恢复）");
        }

        private void RequestBatchDelete()
        {
            var rows = Items.Where(x => x.IsChecked).ToList();
            if (rows.Count == 0) { ErrorText = "请先勾选要移出台账的欠费记录"; return; }
            string desc = string.Join("、", rows.Take(3).Select(r => r.PropertyNo + " " + r.OwnerName));
            if (rows.Count > 3) { desc += " 等 " + rows.Count + " 条"; }
            _batchRows = rows;
            BatchConfirmMessage = "将把 " + rows.Count + " 条欠费记录移出台账：\n" + desc +
                "\n\n只影响欠费台账的显示，账单、收款登记、退款记录、财务报表与收支流水都不受影响，可随时恢复。";
            IsBatchConfirmVisible = true;
        }

        private async Task ConfirmBatchDeleteAsync()
        {
            var rows = _batchRows;
            IsBatchConfirmVisible = false;
            if (rows == null || rows.Count == 0) { return; }
            await RunAsync(async () =>
            {
                await Api.DismissArrearsAsync(new ArrearDismissRequest
                {
                    BillIds = rows.Select(r => r.Dto.BillId).ToList(),
                    Reason = "台账批量移出"
                });
                _batchRows = null;
                await LoadAsync();
            }, "已移出 " + rows.Count + " 条欠费记录（账单一律保持不变，可恢复）");
        }

        /// <summary>CHG-v1.1.2-03：打开「已移出台账」列表。</summary>
        private async Task LoadDismissedAsync()
        {
            await RunAsync(async () =>
            {
                List<ArrearDismissDto> items = await Api.QueryDismissedArrearsAsync();
                DismissedItems.Clear();
                foreach (ArrearDismissDto dto in items ?? new List<ArrearDismissDto>())
                {
                    DismissedItems.Add(new ArrearDismissRow { Dto = dto, AreAmountsVisible = AreAmountsVisible });
                }
                IsDismissedVisible = true;
            }, null);
        }

        /// <summary>CHG-v1.1.2-03：恢复台账（删除剔除记录，账单重新回到台账列表）。</summary>
        private async Task RestoreDismissedAsync(ArrearDismissRow row)
        {
            if (row == null) { return; }
            await RunAsync(async () =>
            {
                await Api.RestoreArrearsAsync(new ArrearDismissRequest { DismissIds = new List<int> { row.Dto.Id } });
                DismissedItems.Remove(row);
                await LoadAsync();
                if (DismissedItems.Count == 0) { IsDismissedVisible = false; }
            }, "已恢复台账：" + row.OwnerText + " " + row.AmountText);
        }
    }
}
