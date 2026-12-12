using System.Collections.ObjectModel;
using System.ComponentModel;

namespace EsUtil.SaveEvidence.App.Core.Models;

/// <summary>保存先フォルダの別名（<see cref="FolderAlias"/>）の一覧。</summary>
/// <remarks>
/// <b>項目の変更も通知する</b>: <see cref="ObservableCollection{T}"/> の変更通知は追加・削除だけであり、
/// 表のセルで名前・展開先・別名を書き換えても通知されない。 本クラスは項目の
/// <see cref="INotifyPropertyChanged.PropertyChanged"/> も購読し、どちらの変更も <see cref="Changed"/> で 1 つにまとめて通知する
/// （保存と保存先の解決を 1 つの購読で追随させるため）。<br/>
/// <b>設定ファイル</b>では配列として保存する（<see cref="Settings.FolderAliases"/>）。
/// </remarks>
public sealed class FolderAliasCollection : ObservableCollection<FolderAlias>
{
    /// <summary>項目の追加・削除・並び替えと、項目の内容の変更を知らせる。</summary>
    public event EventHandler? Changed;

    /// <summary><see cref="FolderAliasCollection"/> の新しいインスタンスを初期化する。</summary>
    public FolderAliasCollection()
    {
    }

    /// <summary>項目を指定して <see cref="FolderAliasCollection"/> の新しいインスタンスを初期化する。</summary>
    /// <param name="items">初期の項目。</param>
    public FolderAliasCollection(IEnumerable<FolderAlias> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        foreach (var item in items)
        {
            Add(item);
        }
    }

    /// <inheritdoc/>
    protected override void InsertItem(int index, FolderAlias item)
    {
        base.InsertItem(index, item);
        Subscribe(item);
        RaiseChanged();
    }

    /// <inheritdoc/>
    protected override void SetItem(int index, FolderAlias item)
    {
        Unsubscribe(this[index]);
        base.SetItem(index, item);
        Subscribe(item);
        RaiseChanged();
    }

    /// <inheritdoc/>
    protected override void RemoveItem(int index)
    {
        Unsubscribe(this[index]);
        base.RemoveItem(index);
        RaiseChanged();
    }

    /// <inheritdoc/>
    protected override void ClearItems()
    {
        foreach (var item in this)
        {
            Unsubscribe(item);
        }

        base.ClearItems();
        RaiseChanged();
    }

    /// <summary>項目の変更を購読する。</summary>
    /// <param name="item">購読する項目。</param>
    private void Subscribe(FolderAlias item) => item.PropertyChanged += OnItemPropertyChanged;

    /// <summary>項目の変更の購読を解除する。</summary>
    /// <param name="item">解除する項目。</param>
    private void Unsubscribe(FolderAlias item) => item.PropertyChanged -= OnItemPropertyChanged;

    /// <summary>項目の内容が変わったときに <see cref="Changed"/> を発火する。</summary>
    /// <param name="sender">変更された項目。</param>
    /// <param name="e">変更の内容。</param>
    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e) => RaiseChanged();

    /// <summary><see cref="Changed"/> を発火する。</summary>
    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
