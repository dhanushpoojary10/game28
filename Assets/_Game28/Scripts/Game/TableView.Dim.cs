using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// A soft dark layer over the felt and the room, under the seats and the hand. While the bid bar or the trump dialog is open the table behind
    /// it goes quiet, so the popup, the seats and your cards stay clear and nothing on the table competes with them.
    /// </summary>
    public sealed partial class TableView
    {
        const float DimAmount = 0.45f;
        Image dim;
        float dimAlpha;
        Coroutine dimRoutine;

        void BuildDim(Transform layer)
        {
            dim = UIKit.Img(layer, "Dim", null, new Color(0f, 0f, 0f, 0f));
            UIKit.Fill(dim.rectTransform);
            dim.raycastTarget = false;
            dim.gameObject.SetActive(false);
        }

        /// <summary>Fades the table behind the popup in or out.</summary>
        public void SetDim(bool on)
        {
            if (dim == null) return;
            if (dimRoutine != null) Tw.Stop(dimRoutine);
            dimRoutine = Tw.Start(DimTo(on ? DimAmount : 0f));
        }

        IEnumerator DimTo(float target)
        {
            float from = dimAlpha;
            if (target > 0f) dim.gameObject.SetActive(true);
            yield return Tw.Run(0.25f, k =>
            {
                if (dim == null) return;
                dimAlpha = Mathf.Lerp(from, target, k);
                dim.color = new Color(0f, 0f, 0f, dimAlpha);
            });
            dimAlpha = target;
            if (dim == null) yield break;
            dim.color = new Color(0f, 0f, 0f, dimAlpha);
            if (target <= 0f) dim.gameObject.SetActive(false);
        }
    }
}
