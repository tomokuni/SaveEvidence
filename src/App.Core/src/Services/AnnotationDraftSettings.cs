using EsUtil.Feature.Annotation;
using EsUtil.Feature.Annotation.Core.Defaults;
using EsUtil.SaveEvidence.App.Core.Models;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>設定ページの「注釈」を、新規作成する注釈の既定値（<see cref="AnnotationDraftDefaults"/>）へ写す。</summary>
/// <remarks>
/// <b>写しは 1 か所に置く</b>: 4 つの UI 版が同じ設定項目から同じ既定値を作る（UI ごとに写し忘れると、
/// 設定ページで色を変えても新規作成した注釈が既定色のままになる。 実測 2026-11-30: 3 つの UI 版で
/// <c>DraftDefaults</c> を設定しておらず、設定が一切反映されていなかった）。<br/>
/// <b>項目と値の対応は EsUtil が単一所有する</b>（<see cref="AnnotationDraftDefaultsFactory.FromText"/>。
/// 本クラスは設定の値を渡すだけ）。<br/>
/// 適用先は注釈レイヤーの <c>DraftDefaults</c> であり、<b>既存の注釈は変わらない</b>
/// （選択枠の色だけは例外。 <see cref="AnnotationSelectionColor"/> を参照）。
/// </remarks>
internal static class AnnotationDraftSettings
{
    /// <summary>設定から新規作成する注釈の既定値を求める。</summary>
    /// <param name="settings">アプリ設定。</param>
    /// <returns>新規作成する注釈の既定値。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> が null の場合。</exception>
    public static AnnotationDraftDefaults Resolve(Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return AnnotationDraftDefaultsFactory.FromText(
            settings.AnnotationFrameBorderColor,
            settings.AnnotationFrameBorderThickness,
            settings.AnnotationFrameFillColor,
            settings.AnnotationFrameCornerRadius,
            settings.AnnotationBubbleBorderColor,
            settings.AnnotationBubbleFillColor,
            settings.AnnotationTextColor,
            settings.AnnotationTextFontSize,
            settings.AnnotationBodyPadding,
            settings.AnnotationTailWidth);
    }

    /// <summary>変更された設定の項目が、既定値の元になっているかを判定する。</summary>
    /// <param name="propertyName">変更された設定の項目名（<see cref="System.ComponentModel.PropertyChangedEventArgs.PropertyName"/>）。</param>
    /// <returns>既定値を適用し直す必要がある場合は <see langword="true"/>。</returns>
    /// <remarks>
    /// <b>項目の一覧を写さない</b>: 判定を UI ごとに書くと、項目を増やしたときに片方だけ適用されない。
    /// 名称の照合は序数比較で行う（設定の項目名は英字のみ）。
    /// </remarks>
    public static bool IsSource(string? propertyName)
        => propertyName is nameof(Settings.AnnotationFrameBorderColor)
            or nameof(Settings.AnnotationFrameBorderThickness)
            or nameof(Settings.AnnotationFrameFillColor)
            or nameof(Settings.AnnotationFrameCornerRadius)
            or nameof(Settings.AnnotationBubbleBorderColor)
            or nameof(Settings.AnnotationBubbleFillColor)
            or nameof(Settings.AnnotationTextColor)
            or nameof(Settings.AnnotationTextFontSize)
            or nameof(Settings.AnnotationBodyPadding)
            or nameof(Settings.AnnotationTailWidth);
}
