using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [UnityTest] public IEnumerator PLAY_V16_PauseAndStyleLegendRespectTextBoundsAndSession()
        {
            StartRun("16080");Click("StartStage");
            string before=StateJson();byte[] checkpoint=File.ReadAllBytes(app.SaveLocation);
            var oldTheme=app.ThemeId11;
            try
            {
                foreach(var theme in ThemeRegistry.All)
                foreach(int scale in new[]{100})
                {
                    app.ApplyTheme11(theme.Id);
                    Click("Pause");
                    // p1.1.5 (UPDATE_PLAN 5.5, V115-D06; TEST_CHANGES T-039): the pause menu names the run's difficulty on a
                    // line of its own (a default run: 一档). The lines must fit the box. V1.1.8 (D5): the seed left this page.
                    Assert.That(InformationText07("Info"),Is.EqualTo("进度已保存\n难度 "+app.Config.Difficulty(app.Session.State.difficultyId).displayName));
                    var info=FindActive<TextMeshProUGUI>("Info");info.ForceMeshUpdate();
                    Assert.That(info.isTextTruncated||info.isTextOverflowing,Is.False,theme.Id+" pause info");
                    Assert.That(info.preferredHeight,Is.LessThanOrEqualTo(info.rectTransform.rect.height+1),theme.Id+" pause info");
                    var pause=FindActive<RectTransform>("Dialog");
                    Assert.That(pause.GetComponentsInChildren<Button>().Where(b=>b.IsInteractable()&&W11PrimaryColoured(b.targetGraphic.color)).Select(b=>b.name),Is.EqualTo(new[]{"Resume"}));
                    Click("Resume");Click("ViewDice");Click("StyleLegend073");
                    var legend=FindActive<RectTransform>("Dialog");
                    var tiles=legend.GetComponentsInChildren<RectTransform>().Where(rect=>rect.name.StartsWith("StyleCell")).ToArray();
                    Assert.That(tiles.Length,Is.EqualTo(8));
                    foreach(var tile in tiles)
                    {
                        var note=tile.Find("Note").GetComponent<TextMeshProUGUI>();note.ForceMeshUpdate();
                        Assert.That(note.fontSize,Is.GreaterThanOrEqualTo(19.5f-.01f),theme.Id);
                        Assert.That(note.textInfo.characterCount,Is.EqualTo(note.text.Length),tile.name);
                        Assert.That(note.isTextTruncated,Is.False,tile.name);
                        Assert.That(note.preferredHeight,Is.LessThanOrEqualTo(note.rectTransform.rect.height+1),theme.Id+" "+scale+" "+tile.name);
                    }
                    Click("CloseDialog");yield return null;
                }
            }
            finally { app.ApplyTheme11(oldTheme,false); }
            Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(checkpoint,File.ReadAllBytes(app.SaveLocation));
        }

        [UnityTest] public IEnumerator PLAY_V16_InternalErrorToastShowsPlayerCopyAndRetainsExactDetails()
        {
            const string raw="数据格式无效：fixture-16";
            typeof(GameApp).GetMethod("QueueNotice07",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(app,new object[]{raw,true});
            app.Refresh();yield return null;
            var toast=FindActive<RectTransform>("Toast");
            Assert.That(toast.Find("Text").GetComponent<TextMeshProUGUI>().text,Is.EqualTo("操作未完成，打开详情可复制错误信息"));
            Click("ToastDetails07");
            Assert.That(InformationText07("NoticeDetailBody"),Is.EqualTo(raw));
            string original=GUIUtility.systemCopyBuffer;
            try { Click("CopyInternalError16");Assert.That(GUIUtility.systemCopyBuffer,Is.EqualTo(raw)); }
            finally { GUIUtility.systemCopyBuffer=original; }
            Click("CloseDialog");Assert.That(app.Session.State,Is.Null);
            Assert.That(File.Exists(app.SaveLocation),Is.False);
        }
    }
}
