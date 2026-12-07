using System;
using System.Globalization;
using System.Windows.Data;

namespace PropertyManagement.Client.Converters
{
    /// <summary>整型相等转换器：参数匹配时 IsChecked=true（用于页签 RadioButton ↔ 枚举值绑定）。</summary>
    public class IntEqualsConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value != null && parameter != null && value.ToString() == parameter.ToString();
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // v2.3.0：RadioButton 取消勾选也会触发 ConvertBack。只有“选中”时才写回页签值；
            // 原实现忽略 value，取消旧页签时会再次写旧值，导致视觉页签与 RefundType 可能错位。
            if (!(value is bool) || !(bool)value) { return Binding.DoNothing; }
            int result;
            return int.TryParse(parameter == null ? null : parameter.ToString(), out result) ? (object)result : 0;
        }
    }
}
