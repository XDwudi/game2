using System;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using UnityEngine;

namespace DiceCraft
{
    // v1.1.6 work package W7d (DEV_PLAN 9.4 "调试工作区：设星级、选骰组"; W7C_NOTES 3 and 7): the debug workspace sets a card's
    // star (one star or diamond, unique cards too), edits its whole enchantment list in the order gained, and starts a new
    // debug run of any starting set. The interface decides nothing: the candidate goes to the session with "应用场景" and a
    // combination it does not take is reported in the session's own words (the status line shows result.error).
    public sealed partial class GameApp
    {
        private string debugNewSet116;

        /// <summary>The star row and the enchantment list editor of the selected card in the scene candidate.</summary>
        private void DrawDebugStarAndEnchantments116(Transform p,ControllerInstance selected,ref float y)
        {
            UiKit.Text(p,"DebugStarTitle116","星级",10,y,200,48,23,UiKit.Muted);
            UiKit.Button(p,"DebugStar1","一星",220,y,320,48,()=>{selected.star=1;DraftChanged();},true,selected.star!=2);
            UiKit.Button(p,"DebugStar2","钻石",560,y,320,48,()=>{selected.star=2;DraftChanged();},true,selected.star==2);
            y+=62;
            var list=selected.Enchantments();
            UiKit.Text(p,"DebugEnchantList116","附魔（按获得顺序）："+(list.Length==0?EnchantShort("none"):string.Join(" → ",list.Select((e,i)=>(i+1)+". "+EnchantShort(e)))),10,y,1430,40,23,UiKit.TextColor);y+=48;
            // "只留" a single enchantment (the former row, by the same names) and "none" for none.
            UiKit.Text(p,"DebugEnchantOnlyTitle116","只留",10,y,200,48,23,UiKit.Muted);
            for(int i=0;i<DebugEnchantments.Length;i++)
            {
                string enchant=DebugEnchantments[i];bool only=enchant=="none"?list.Length==0:list.Length==1&&list[0]==enchant;
                UiKit.Button(p,"DebugEnchant"+enchant,EnchantShort(enchant),220+i*242,y,226,48,()=>{selected.SetEnchantments(enchant=="none"?Array.Empty<string>():new[]{enchant});DraftChanged();},true,only);
            }
            y+=60;
            // Appended at the end of the list, whatever is on it already: the session says what a card may carry.
            UiKit.Text(p,"DebugEnchantAddTitle116","追加",10,y,200,48,23,UiKit.Muted);
            var kinds=DebugEnchantments.Where(e=>e!="none").ToArray();
            for(int i=0;i<kinds.Length;i++)
            {
                string enchant=kinds[i];
                UiKit.Button(p,"DebugEnchantAdd116_"+enchant,"+ "+EnchantShort(enchant),220+i*246,y,232,48,()=>{selected.SetEnchantments(selected.Enchantments().Concat(new[]{enchant}).ToArray());DraftChanged();});
            }
            y+=60;
            for(int i=0;i<list.Length;i++)
            {
                int at=i;
                UiKit.Button(p,"DebugEnchantAt116_"+i,"移除第 "+(i+1)+" 个 · "+EnchantShort(list[i]),(i%3)*485,y+(i/3)*60,465,48,()=>{var now=selected.Enchantments().ToList();if(at<now.Count)now.RemoveAt(at);selected.SetEnchantments(now.ToArray());DraftChanged();});
            }
            if(list.Length>0)y+=((list.Length+2)/3)*60;
            // The limits of a normal run, as the rules give them for this card (a debug workspace may hold any list the session takes).
            UiKit.Text(p,"DebugEnchantLimit116","正式对局里这张卡最多 "+ControllerRules.MaxEnchantments(Config,selected,false)+" 个附魔（无尽里 "+ControllerRules.MaxEnchantments(Config,selected,true)+" 个）；调试工作区按会话的校验，应用时不接受的会写出原因。",10,y,1430,64,21,UiKit.Muted);y+=72;
            if(list.Any(e=>!ControllerRules.IsEnchantmentLegal(selected.definitionId,e,Config)))UiKit.Text(p,"DebugEnchantWarning","此附魔只允许调试构造；非提交能力不会触发计分附魔。",10,y,1430,35,21,UiKit.Gold);y+=40;
        }

        /// <summary>The resource page's starting-set row: choose a set and start a new blank debug run of it.</summary>
        private void DrawDebugStartingSet116(Transform p,ref float y)
        {
            string current=ViewState?.startingSetId??GameConfig.StandardSetId,chosen=debugNewSet116??current;
            UiKit.Text(p,"DebugSetTitle116","骰组（现在是"+Config.StartingSet(current).displayName+"）· 选一个骰组，新建空白组合试验",10,y,1430,40,23,UiKit.Teal);y+=50;
            var sets=Config.startingSets.Where(s=>s!=null).ToArray();
            for(int i=0;i<sets.Length;i++)
            {
                string id=sets[i].id;
                UiKit.Button(p,"DebugSet116_"+id,sets[i].displayName,(i%3)*485,y+(i/3)*62,465,50,()=>{debugNewSet116=id;ShowDebugPanel();},true,chosen==id);
            }
            y+=((sets.Length+2)/3)*62+6;
            UiKit.Button(p,"DebugNewRunOfSet116","用"+Config.StartingSet(chosen).displayName+"新建空白组合试验",10,y,700,52,()=>NewDebugRunOfSet116(chosen),!IsBusy&&Session?.HasPendingSave!=true);
            y+=70;
        }

        /// <summary>A new blank debug workspace of a starting set (GameSession.CreateDebugWorkspace); the session's reason when it refuses.</summary>
        public bool NewDebugRunOfSet116(string setId)
        {
            if(!StartupReady07||!DebugUnlocked||IsBusy||Session?.HasPendingSave==true)return false;
            debugSaves=debugSaves??new AtomicSaveStore(Path.Combine(SaveDirectoryOverride??Application.persistentDataPath,"debug-run.json"),Config,SaveSlotPolicy.Debug);
            GameSession created;
            try{created=GameSession.CreateDebugWorkspace(Config,debugSaves,null,setId);}
            catch(Exception e) when(!(e is OutOfMemoryException)){debugMessage=e.Message;ShowDebugPanel();return false;}
            Session=created;debugNewSet116=null;StartRunClock07();tutorial=false;inMenu=false;Refresh();LoadDebugDraft();
            debugMessage="已用"+Config.StartingSet(Session.StateView.startingSetId).displayName+"新建空白组合试验。";ShowDebugPanel();return true;
        }
    }
}
