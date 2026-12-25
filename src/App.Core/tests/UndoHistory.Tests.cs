using EsUtil.Platform.Core.Imaging;
using EsUtil.SaveEvidence.App.Core.Models;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="UndoHistory"/> の単体テスト（Undo / Redo の動作確認）。</summary>
/// <remarks>
/// Undo 実行時に現在の画像が Redo スタックへ退避され、Redo で戻せることを検証する。<br/>
/// 新しい操作（<see cref="UndoHistory.Push"/>）で Redo 履歴がクリアされることも検証する。
/// </remarks>
public class UndoHistoryTests
{
    /// <summary>テスト用の画像（size x size・読み取りの面）を生成する。</summary>
    /// <param name="size">一辺のピクセル数（既定 10）。</param>
    /// <returns>生成した画像（読み取りの面）。 破棄は呼び出し側。</returns>
    /// <remarks>履歴は読み取りの面で保持されるため、生成した画像を凍結して 0 コピーで渡す。</remarks>
    private static EsReadOnlyBitmap CreateBitmap(int size = 10)
    {
        using var bitmap = EsBitmap.Create(size, size);
        bitmap.SetReadOnly();
        return EsReadOnlyBitmap.FromBitmap(bitmap);
    }

    [Fact]
    internal void Undo_現在の画像をRedoスタックへ退避して復元する()
    {
        var stack = new UndoHistory();
        var img1 = CreateBitmap();
        var img2 = CreateBitmap();

        stack.Push(img1);
        img1.Dispose();

        // Undo: 現在の画像（img2）を Redo へ退避し、img1 を復元する
        var restored = stack.Undo(img2);

        Assert.NotNull(restored);
        Assert.Equal(0, stack.Count);
        Assert.Equal(1, stack.RedoCount);

        // Redo: 退避した img2 が返る
        var redone = stack.Redo();
        Assert.NotNull(redone);
        Assert.Equal(0, stack.RedoCount);

        restored!.Dispose();
        redone!.Dispose();
        img2.Dispose();
    }

    [Fact]
    internal void Redo_スタックが空ならnullを返す()
    {
        var stack = new UndoHistory();

        Assert.Null(stack.Redo());
    }

    [Fact]
    internal void Undo_スタックが空ならnullを返しRedoへ退避しない()
    {
        var stack = new UndoHistory();
        var img = CreateBitmap();

        Assert.Null(stack.Undo(img));
        Assert.Equal(0, stack.RedoCount);

        img.Dispose();
    }

    [Fact]
    internal void Push_新しい操作でRedo履歴がクリアされる()
    {
        var stack = new UndoHistory();
        var img1 = CreateBitmap();
        var img2 = CreateBitmap();
        var img3 = CreateBitmap();

        stack.Push(img1);
        img1.Dispose();

        // Undo して Redo が 1 件ある状態
        var restored = stack.Undo(img2);
        Assert.NotNull(restored);
        Assert.Equal(1, stack.RedoCount);
        restored!.Dispose();

        // 新しい操作（Push）で Redo がクリアされる
        stack.Push(img3);

        Assert.Equal(0, stack.RedoCount);
        Assert.Equal(1, stack.Count);

        img2.Dispose();
        img3.Dispose();
    }

    [Fact]
    internal void Clear_UndoとRedoの両方が破棄される()
    {
        var stack = new UndoHistory();
        var img1 = CreateBitmap();
        var img2 = CreateBitmap();

        stack.Push(img1);
        img1.Dispose();
        var restored = stack.Undo(img2);
        Assert.NotNull(restored);
        restored!.Dispose();

        // Undo スタックと Redo スタックの両方が残っている
        Assert.Equal(0, stack.Count);
        Assert.Equal(1, stack.RedoCount);

        stack.Clear();

        Assert.Equal(0, stack.Count);
        Assert.Equal(0, stack.RedoCount);

        img2.Dispose();
    }

    [Fact]
    internal void GetUndoHistory_Pushした順で古い順に取得できる()
    {
        var stack = new UndoHistory();
        var img1 = CreateBitmap(10);
        var img2 = CreateBitmap(11);

        // Push は独立した画素の複製を積むため、元の画像は破棄しても履歴には影響しない
        stack.Push(img1);
        stack.Push(img2);
        img1.Dispose();
        img2.Dispose();

        var history = stack.GetUndoHistory();

        // 古い順（_stack[0] が最古）で取得できる（複製のためサイズで判別）
        Assert.Equal(2, history.Count);
        Assert.Equal(10, history[0].Size.Width);
        Assert.Equal(10, history[0].Size.Height);
        Assert.Equal(11, history[1].Size.Width);
        Assert.Equal(11, history[1].Size.Height);
    }

    [Fact]
    internal void GetRedoHistory_Undoで退避された順に取得できる()
    {
        var stack = new UndoHistory();
        var img1 = CreateBitmap(10);
        var img2 = CreateBitmap(11);
        var img3 = CreateBitmap(12);

        // _stack = [img1', img2']
        stack.Push(img1);
        img1.Dispose();
        stack.Push(img2);
        img2.Dispose();

        // Undo 1回目: 現在の img3 を退避 → _redoStack = [img3']、img2' を復元
        var restored1 = stack.Undo(img3);
        Assert.NotNull(restored1);

        // Undo 2回目: 現在の restored1（img2 の複製）を退避 → _redoStack = [img3', img2'']、img1' を復元
        var restored2 = stack.Undo(restored1);
        Assert.NotNull(restored2);

        var history = stack.GetRedoHistory();

        // 退避された順（_redoStack[0] が現在に最も近い未来）で取得できる（複製のためサイズで判別）
        Assert.Equal(2, history.Count);
        Assert.Equal(12, history[0].Size.Width);
        Assert.Equal(12, history[0].Size.Height);
        Assert.Equal(11, history[1].Size.Width);
        Assert.Equal(11, history[1].Size.Height);

        restored1!.Dispose();
        restored2!.Dispose();
        img3.Dispose();
    }

    [Fact]
    internal void GetUndoHistory_スタックが空なら空リストを返す()
    {
        var stack = new UndoHistory();

        Assert.Empty(stack.GetUndoHistory());
        Assert.Empty(stack.GetRedoHistory());
    }

    /// <summary>画素メモリの上限を超える操作は古い画像から破棄する。</summary>
    [Fact]
    internal void Push_画素メモリ上限を超えると古い画像を破棄する()
    {
        var stack = new UndoHistory(maxRetainedMemoryBytes: 2000);
        var images = new EsReadOnlyBitmap[4];
        for (var i = 0; i < images.Length; i++)
        {
            images[i] = CreateBitmap(10 + i);
            stack.Push(images[i]);
        }

        var history = stack.GetUndoHistory();

        Assert.True(stack.RetainedMemoryBytes <= stack.MaxRetainedMemoryBytes);
        Assert.NotEmpty(history);
        Assert.Equal(13, history[^1].Size.Width);

        foreach (var image in images)
        {
            image.Dispose();
        }
        stack.Clear();
    }
}
