using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace WinUi_NetRadio.Models;

/// <summary>为所有绑定模型提供统一的 INotifyPropertyChanged 实现。</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    // 值未变化时不发送通知，避免输入、滑块和动画属性造成多余刷新。
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
