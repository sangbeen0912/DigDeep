using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DigDeep.Forge
{
    public enum ForgePage { Forge, Map, Battle, Codex }
    public sealed class ForgeScreen : MonoBehaviour
    {
        public ForgePage page;
        public GameSettings miningSettings;
        public ForgeSettings settings;
        public Font font;
        public Sprite moneyIcon, energyIcon;
        public Sprite forgeBackground,mapBackground,battleBackground,ironSword,frameSkin,primarySkin,shopSkin,inventorySkin;
        public ForgeSession Session { get; private set; }
        public RectTransform Root { get; private set; }
        public ForgeInput Input { get; private set; }
        public bool Busy => Time.unscaledTime < busyUntil;
        public string Modal { get; private set; }
        readonly ProgressStore store = new ProgressStore();
        sealed class ActionTarget { public string Id;public Image Image;public Func<bool> Enabled;public Text Caption;public bool Primary,Invisible; }
        sealed class ItemRow { public ForgeItemDefinition Item;public Text Caption; }
        sealed class ListArea { public Rect Area;public RectTransform Content;public float Height,Offset,Origin; }
        readonly List<ActionTarget> actions=new List<ActionTarget>();
        readonly List<ItemRow> itemRows=new List<ItemRow>(),shopRows=new List<ItemRow>();
        readonly List<ListArea> lists=new List<ListArea>();
        ListArea scrolling;
        RectTransform itemsPanel,shopPanel,confirmPanel,codexPanel,energyHelpPanel;
        Text totemStatus;
        Image totemPlate;
        readonly Text[] chanceValues=new Text[4];
        Text costMoney,costEnergy;
        Image battleOutcomePlate,battleRulePlate;
        Text walletMoney,walletEnergy,level,status,enhanceCaption,confirmTitle,confirmHint,confirmYes,enemyHp,resultTitle,detailTitle,detailReward,detailClaim;
        Image hpFill,detailImage,resultReturn,confirmIcon;
        ForgeEnhancementFx enhancementFx;
        readonly Text[] slotCaptions=new Text[2];
        readonly Image[] slotIcons=new Image[2];
        string selectedItem,selectedMonster,pressedAction;
        float busyUntil,attackStarted;
        HuntAttackResult attackResult;
        int displayedRevision=-1,lastDisplayedHealth=-1;
        bool stylesDirty=true,wasBusy,attackVisualFinished,layoutReady;
        Rect previousSafeArea;
        int previousWidth,previousHeight;
        string maximumHealth;
        readonly Vector3[] corners=new Vector3[4];
        readonly Color dark=JournalUi.Ink,panel=JournalUi.Paper,muted=JournalUi.PaperShade,gold=JournalUi.Ochre;
        public void Awake()
        {
            if(Root!=null)return;
#if !UNITY_EDITOR
            if(CloudProgress.Instance==null||!CloudProgress.Instance.Ready){UnityEngine.SceneManagement.SceneManager.LoadScene("Title");enabled=false;return;}
#endif
            if(miningSettings==null||settings==null){Debug.LogError("Forge scene settings are missing.");enabled=false;return;}
            Session=new ForgeSession(settings,store.Load(miningSettings),store.Save);
            if(font==null)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas=new GameObject("Forge canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform,false);canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<CanvasScaler>().uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
            Root=Node(canvas.transform,"Portrait 480x854",new Rect(0,0,480,854));Root.anchorMin=Root.anchorMax=Root.pivot=new Vector2(.5f,.5f);
            var stageBackground=settings.Stage(Session.Progress.selectedStage)?.battleBackground;
            var backdrop=page==ForgePage.Forge?forgeBackground:page==ForgePage.Map?mapBackground:page==ForgePage.Battle?(stageBackground!=null?stageBackground:battleBackground):null;
            Box(Root,"Background",new Rect(0,0,480,854),backdrop!=null?Color.white:dark,backdrop);
            if(page==ForgePage.Forge&&forgeBackground!=null)gameObject.AddComponent<ForgeAmbience>().Initialize(Root);
            if(page==ForgePage.Forge)BuildForge();else if(page==ForgePage.Map)BuildMap();else if(page==ForgePage.Battle)BuildBattle();else BuildCodex();
            Input=gameObject.AddComponent<ForgeInput>();Input.Initialize(this);Refresh();LateUpdate();
        }
        public void LateUpdate()
        {
            if(Root==null)return;
            var safe=Screen.safeArea;
            if(!layoutReady||safe!=previousSafeArea||Screen.width!=previousWidth||Screen.height!=previousHeight)
            {
                layoutReady=true;previousSafeArea=safe;previousWidth=Screen.width;previousHeight=Screen.height;
                Root.localScale=Vector3.one*Mathf.Min(safe.width/480,safe.height/854);
                Root.anchoredPosition=safe.center-new Vector2(Screen.width,Screen.height)*.5f;
            }
            if(wasBusy!=Busy){wasBusy=Busy;stylesDirty=true;}
            if(Session.Revision!=displayedRevision)Refresh();
            if(page==ForgePage.Battle&&attackResult!=null&&!attackVisualFinished)
            {
                float t=Mathf.Clamp01((Time.unscaledTime-attackStarted)/.8f);
                float hp=Mathf.Lerp(attackResult.monster.health,attackResult.remainingHealth,t);
                hpFill.rectTransform.sizeDelta=new Vector2(366*hp/attackResult.monster.health,16);
                int displayedHealth=Mathf.CeilToInt(hp);
                if(lastDisplayedHealth!=displayedHealth){lastDisplayedHealth=displayedHealth;enemyHp.text="체력 "+displayedHealth+" / "+maximumHealth;}
                if(!Busy&&t>=1)
                {
                    resultTitle.text=attackResult.killed?"처치 성공!\n검은 0강 철검으로 돌아왔어요.":"처치 실패\n검은 0강, 적은 다음 도전 때 회복돼요.";
                    resultReturn.gameObject.SetActive(true);attackVisualFinished=true;stylesDirty=true;
                }
            }
            if(!stylesDirty)return;stylesDirty=false;
            foreach(var a in actions)
            {
                if(a.Image==null||!a.Image.gameObject.activeInHierarchy||a.Invisible)continue;bool ready=a.Enabled();
                if(a.Image is JournalImage surface){surface.Disabled=!ready;surface.Pressed=ready&&a.Id==pressedAction;}
                if(a.Caption!=null)a.Caption.color=a.Primary?JournalUi.Ink:ready?(a.Image is JournalImage j&&(j.Kind==JournalKind.PaperButton||j.Kind==JournalKind.Slot)?JournalUi.Ink:JournalUi.Light):JournalUi.MutedInk;
            }
        }
        void Header(string title)
        {Frame(Root,"Page heading",new Rect(12,12,456,72));Button(Root,"back",new Rect(20,20,154,50),"돌아가기",()=>!Busy);Label(Root,"Page title",new Rect(180,20,280,50),title,25,gold,TextAnchor.MiddleRight);}
        void BuildForge()
        {
            Frame(Root,"Wallet",new Rect(20,18,270,82));
            Box(Root,"Money icon",new Rect(31,29,28,28),Color.white,moneyIcon);Box(Root,"Energy icon",new Rect(31,65,28,24),Color.white,energyIcon);
            walletMoney=Label(Root,"Money",new Rect(70,25,207,30),"",21,gold);
            walletEnergy=Label(Root,"Energy",new Rect(70,61,164,30),"",21,new Color32(63,216,226,255));
            Button(Root,"energy-help",new Rect(240,55,44,44),"?");
            Button(Root,"back",new Rect(20,110,176,50),"채굴로 돌아가기");Button(Root,"codex",new Rect(330,20,130,54),"도감");
            Button(Root,"shop",new Rect(330,94,130,50),"상점");
            Frame(Root,"Workshop title",new Rect(140,181,200,46));
            Label(Root,"Forge title",new Rect(140,181,200,46),"대장간",30,gold,TextAnchor.MiddleCenter);
            string[] chanceTitles={"성공","유지","손상","파괴"};
            Color[] chanceColors={JournalUi.Success,JournalUi.MutedInk,JournalUi.Ochre,JournalUi.Danger};
            for(int i=0;i<4;i++)
            {
                float x=20+i*112;var chanceCard=Frame(Root,"Chance card "+i,new Rect(x,239,104,66));
                Label(chanceCard.transform,"Chance title "+i,new Rect(5,4,94,22),chanceTitles[i],14,new Color32(184,204,213,255),TextAnchor.MiddleCenter);
                chanceValues[i]=Label(chanceCard.transform,"Chance value "+i,new Rect(4,26,96,34),"",22,chanceColors[i],TextAnchor.MiddleCenter);chanceValues[i].fontStyle=FontStyle.Bold;
            }
            totemPlate=Frame(Root,"Totem status plate",new Rect(20,160,440,21));
            totemStatus=Label(Root,"Permanent totems",new Rect(25,160,430,21),"",13,JournalUi.Ink,TextAnchor.MiddleCenter);
            Graphic sword;
            if(ironSword!=null)
            {
                sword=Picture(Root,"Iron sword",new Rect(191,317,98,220),ironSword,Color.white);
            }
            else sword=Glyph(Root,"Iron sword",new Rect(161,312,158,230),ForgeGlyphKind.Sword);
            Frame(Root,"Sword nameplate",new Rect(140,540,200,36));
            level=Label(Root,"Sword level",new Rect(90,540,300,36),"철검 +0",22,Color.white,TextAnchor.MiddleCenter);
            for(int i=0;i<2;i++)
            {
                var socket=Frame(Root,"Item socket "+i,new Rect(75+i*175,578,155,42));
                slotIcons[i]=Box(socket.transform,"Selected icon",new Rect(10,5,28,32),Color.white);slotIcons[i].preserveAspect=true;
                slotCaptions[i]=Label(socket.transform,"Selected item",new Rect(14,1,127,40),"빈 슬롯",16,gold,TextAnchor.MiddleCenter);
            }
            Button(Root,"items",new Rect(20,625,120,56),"가방");Button(Root,"hunt",new Rect(340,625,120,56),"사냥하기");
            Frame(Root,"Enhancement materials",new Rect(65,685,350,45));
            Picture(Root,"Enhance money icon",new Rect(78,696,24,24),moneyIcon,Color.white);
            Picture(Root,"Enhance energy icon",new Rect(253,696,24,24),energyIcon,Color.white);
            costMoney=Label(Root,"Enhance money amount",new Rect(110,691,136,32),"",21,JournalUi.Ink);
            costEnergy=Label(Root,"Enhance energy amount",new Rect(285,691,118,32),"",21,JournalUi.Teal);
            status=Label(Root,"Enhancement status",new Rect(24,811,432,27),"",14,JournalUi.Light,TextAnchor.MiddleCenter);
            enhanceCaption=Button(Root,"enhance",new Rect(115,738,250,66),"강화하기",()=>Session.CanEnhance&&!Busy).GetComponentInChildren<Text>();
            enhancementFx=Node(Root,"Enhancement effects",new Rect(0,0,480,854)).gameObject.AddComponent<ForgeEnhancementFx>();
            enhancementFx.Initialize(sword,JournalUi.Heading(font));
        }
        void BuildMap()
        {
            Header("사냥 지도");
            Frame(Root,"Map hint paper",new Rect(28,88,424,48));
            Label(Root,"Map hint",new Rect(28,85,424,54),"길을 따라 새로운 구역으로",21,Color.white,TextAnchor.MiddleCenter);
            var route=Node(Root,"World route",new Rect(0,0,480,854)).gameObject.AddComponent<ForgeMapGraphic>();route.raycastTarget=false;
            var stages=settings.stages??Array.Empty<HuntStageDefinition>();
            for(int i=0;i<ForgeMapGraphic.Points.Length;i++)
            {
                var pos=ForgeMapGraphic.Points[i];var stage=i<stages.Length?stages[i]:null;
                bool ready=stage!=null&&Session.StageUnlocked(stage.id),done=stage!=null&&Session.StageCleared(stage.id);
                route.available[i]=ready;route.cleared[i]=done;
                Label(Root,"Map node number "+i,new Rect(pos.x-29,pos.y-29,58,58),done?"✓":ready?(i+1).ToString():"?",27,ready?Color.white:new Color32(128,147,150,255),TextAnchor.MiddleCenter);
                Frame(Root,"Map node label "+i,new Rect(pos.x-67,pos.y+42,134,34));
                Label(Root,"Map node title "+i,new Rect(pos.x-63,pos.y+44,126,30),ready?stage.title:"미지의 지역",16,ready?gold:new Color32(142,162,165,255),TextAnchor.MiddleCenter);
                if(stage!=null)
                {
                    var id=stage.id;var hit=Box(Root,"Map node hit "+i,new Rect(pos.x-43,pos.y-40,86,84),Color.clear);
                    actions.Add(new ActionTarget{Id="stage:"+id,Image=hit,Enabled=()=>Session.StageUnlocked(id),Invisible=true});
                }
            }
            route.SetVerticesDirty();
            Frame(Root,"Map legend",new Rect(20,718,440,110));
            var next=stages.FirstOrDefault(s=>Session.StageUnlocked(s.id)&&!Session.StageCleared(s.id));
            Label(Root,"Map destination",new Rect(38,728,404,36),next!=null?next.title:"탐험 완료!",21,gold,TextAnchor.MiddleCenter);
            Label(Root,"Map instructions",new Rect(38,766,404,54),next!=null?"구역 지점을 눌러 탐험하세요.":"완료한 지점을 눌러 도감 보상을 확인하세요.",17,Color.white,TextAnchor.MiddleCenter);
        }
        void BuildBattle()
        {
            Header("조우");var enemy=Session.CurrentMonster;bool boss=enemy!=null&&settings.Stage(Session.Progress.selectedStage)?.boss==enemy.id;
            Frame(Root,"Enemy nameplate",new Rect(30,135,420,54));
            Label(Root,"Enemy name",new Rect(30,137,420,50),enemy!=null?enemy.RarityTitle+" · "+enemy.title:"탐험 완료",28,Color.white,TextAnchor.MiddleCenter);
            Box(Root,"Health background",new Rect(55,205,370,20),new Color32(9,17,23,255));
            hpFill=Box(Root,"Health fill",new Rect(57,207,enemy!=null?366:0,16),new Color32(152,62,67,255));
            Frame(Root,"Health caption",new Rect(140,235,200,38));
            enemyHp=Label(Root,"Enemy health",new Rect(60,237,360,35),enemy!=null?"체력 "+enemy.health.ToString("0.##"):"체력 —",18,Color.white,TextAnchor.MiddleCenter);
            var enemyImage=Picture(Root,"Enemy image",new Rect(110,310,260,240),enemy?.image,Color.white);enemyImage.enabled=enemy?.image!=null;
            var enemyGlyph=Glyph(Root,"Unknown enemy",new Rect(150,330,180,180),ForgeGlyphKind.Unknown);enemyGlyph.gameObject.SetActive(enemy?.image==null);
            battleRulePlate=Frame(Root,"Sword consumption rule",new Rect(40,575,400,122));battleRulePlate.gameObject.SetActive(enemy!=null);
            Label(battleRulePlate.transform,"Sword rule heading",new Rect(18,10,364,30),"공격 한 번에 검 한 자루",20,JournalUi.Ink,TextAnchor.MiddleCenter);
            Label(battleRulePlate.transform,"Sword rule explanation",new Rect(18,47,364,63),"성공·실패와 관계없이 소모돼요.\n사용 후 0강 철검으로 돌아가요.",17,JournalUi.Ink,TextAnchor.MiddleCenter);
            battleOutcomePlate=Frame(Root,"Battle outcome",new Rect(40,565,400,112));battleOutcomePlate.gameObject.SetActive(enemy==null);
            resultTitle=Label(Root,"Attack result",new Rect(40,565,400,100),enemy==null?"이 구역의 탐험을 완료했어요.\n도감에서 최초 보상을 확인하세요.":"",22,gold,TextAnchor.MiddleCenter);
            Button(Root,"attack",new Rect(110,720,260,64),"공격하기",()=>Session.CanAttack&&!Busy&&attackResult==null);
            resultReturn=Button(Root,"result-return",new Rect(110,720,260,64),"대장간으로 돌아가기",()=>attackResult!=null&&!Busy);resultReturn.gameObject.SetActive(false);
        }
        void BuildCodex()
        {
            Header("몬스터 도감");Label(Root,"Codex hint",new Rect(30,100,420,48),"처치 기록과 최초 보상을 확인하세요.",18,Color.white,TextAnchor.MiddleCenter);
            var list=CreateList(Root,"Codex list",new Rect(30,170,420,610));int n=0;
            foreach(var enemy in settings.monsters??Array.Empty<HuntMonsterDefinition>())
            {
                if(enemy==null)continue;var current=enemy;bool known=Session.Progress.discovered.Contains(enemy.id);
                Rect r=new Rect(n%3*144,n/3*154,132,142);Button(list.Content,"monster:"+enemy.id,r,"",()=>Session.Progress.discovered.Contains(current.id));
                if(known&&enemy.image!=null)Picture(list.Content,"Portrait "+n,new Rect(r.x+28,r.y+10,76,76),enemy.image,Color.white);
                else Glyph(list.Content,"Silhouette "+n,new Rect(r.x+32,r.y+10,68,70),ForgeGlyphKind.Unknown);
                Label(list.Content,"Monster name "+n,new Rect(r.x+4,r.y+85,124,24),known?enemy.title:"???",16,Color.white,TextAnchor.MiddleCenter);
                Label(list.Content,"Reward state "+n,new Rect(r.x+4,r.y+113,124,23),Session.Progress.claimedRewards.Contains(enemy.id)?"수령 완료":known?"최초 처치":"미발견",13,gold,TextAnchor.MiddleCenter);n++;
            }
            SetHeight(list,Mathf.Ceil(n/3f)*154);
            if(n==0)Label(Root,"Empty codex",new Rect(45,350,390,120),"아직 등록된 몬스터가 없어요.\n처치한 몬스터와 보상이 이곳에 쌓여요.",20,new Color32(140,161,171,255),TextAnchor.MiddleCenter);
        }
        void BuildEnergyHelp()
        {
            energyHelpPanel=Panel("Energy help panel","에너지 안내");
            Label(energyHelpPanel,"Energy source instructions",new Rect(48,237,384,64),"채굴한 광물을 모아\n제련 > 에너지 변환에서 바꿔요.",19,JournalUi.Ink,TextAnchor.MiddleCenter);
            var recipes=CreateList(energyHelpPanel,"Energy recipe list",new Rect(40,318,400,222));int n=0;
            foreach(var entry in OreCatalog.All.Where(e=>miningSettings.ConversionRate(e.Kind)>0))
            {
                var row=Frame(recipes.Content,"Recipe "+entry.Kind,new Rect(0,n*74,400,64));
                Label(row.transform,"Recipe value",new Rect(14,6,372,52),entry.Name+" 1개 → 에너지 "+GameSettings.FormatEnergy(miningSettings.ConversionRate(entry.Kind)),18,JournalUi.Ink,TextAnchor.MiddleCenter);n++;
            }
            SetHeight(recipes,n*74);
            Label(energyHelpPanel,"Energy use heading",new Rect(48,558,384,34),"어디에 쓰나요?",22,JournalUi.Ink,TextAnchor.MiddleCenter);
            Label(energyHelpPanel,"Energy uses",new Rect(48,601,384,80),"장비 제작 · 검 강화에 사용해요.\n대장간에서는 돈과 함께 소모돼요.",18,JournalUi.Ink,TextAnchor.MiddleCenter);
        }
        void BuildItemPanels()
        {
            itemsPanel=Panel("Items panel","가방");shopPanel=Panel("Shop panel","대장간 상점");
            Label(itemsPanel,"Item limit",new Rect(40,230,400,30),"서로 다른 스크롤을 최대 2개 선택해요.",16,gold,TextAnchor.MiddleCenter);
            Label(shopPanel,"Shop hint",new Rect(40,230,400,30),"강화에 사용할 스크롤",16,gold,TextAnchor.MiddleCenter);
            var itemList=CreateList(itemsPanel,"Item grid",new Rect(40,280,400,400));
            var shopList=CreateList(shopPanel,"Shop grid",new Rect(40,280,400,400));int a=0,b=0;
            foreach(var definition in settings.items??Array.Empty<ForgeItemDefinition>())
            {
                if(definition==null)continue;var item=definition;
                itemRows.Add(ItemCard(itemList,item,a++,"item:"+item.id,()=>true));
                if(item.purchasable)shopRows.Add(ItemCard(shopList,item,b++,"buy:"+item.id,()=>Session.CanBuy(item.id)));
            }
            SetHeight(itemList,Mathf.Ceil(a/2f)*152);SetHeight(shopList,Mathf.Ceil(b/2f)*152);
            confirmPanel=Node(Root,"Item confirmation",new Rect(0,0,480,854));Box(confirmPanel,"Shade",new Rect(0,0,480,854),new Color(0,0,0,.8f));
            Frame(confirmPanel,"Confirmation card",new Rect(40,275,400,315));
            confirmIcon=Box(confirmPanel,"Selected scroll",new Rect(216,292,48,48),Color.white);confirmIcon.preserveAspect=true;
            confirmTitle=Label(confirmPanel,"Question",new Rect(60,347,360,76),"",22,Color.white,TextAnchor.MiddleCenter);
            confirmHint=Label(confirmPanel,"Hint",new Rect(65,427,350,60),"",16,gold,TextAnchor.MiddleCenter);
            var yes=Button(confirmPanel,"confirm-item",new Rect(65,505,165,55),"사용",()=>!string.IsNullOrEmpty(selectedItem)&&(Session.IsArmed(selectedItem)||Session.CanArm(selectedItem)));
            confirmYes=yes.GetComponentInChildren<Text>();Button(confirmPanel,"cancel-item",new Rect(250,505,165,55),"취소");
            itemsPanel.gameObject.SetActive(false);shopPanel.gameObject.SetActive(false);confirmPanel.gameObject.SetActive(false);
        }
        ItemRow ItemCard(ListArea list,ForgeItemDefinition item,int index,string action,Func<bool> allowed)
        {
            float x=index%2*208,y=index/2*152;
            Button(list.Content,action,new Rect(x,y,192,140),"",allowed);
            if(item.icon!=null)Box(list.Content,"Item icon "+item.id,new Rect(x+12,y+10,40,46),Color.white,item.icon).preserveAspect=true;
            else Glyph(list.Content,"Item glyph "+item.id,new Rect(x+12,y+10,40,46),ForgeGlyphKind.Scroll);
            Label(list.Content,"Item name "+item.id,new Rect(x+62,y+10,116,46),item.title,17,Color.white);
            Label(list.Content,"Item effect "+item.id,new Rect(x+10,y+60,172,44),item.description,14,new Color32(178,195,202,255));
            return new ItemRow{Item=item,Caption=Label(list.Content,"Item amount "+item.id,new Rect(x+10,y+109,172,24),"",15,gold)};
        }
        void BuildCodexDetail()
        {
            codexPanel=Panel("Codex detail","최초 처치 보상");
            detailTitle=Label(codexPanel,"Monster title",new Rect(50,235,380,44),"",24,Color.white,TextAnchor.MiddleCenter);
            detailImage=Picture(codexPanel,"Monster portrait",new Rect(165,295,150,140),null,Color.white);
            detailReward=Label(codexPanel,"First reward",new Rect(50,458,380,172),"",20,gold,TextAnchor.MiddleCenter);
            var claim=Button(codexPanel,"claim",new Rect(80,651,320,55),"보상 받기",()=>Session.CanClaim(selectedMonster));detailClaim=claim.GetComponentInChildren<Text>();
            codexPanel.gameObject.SetActive(false);
        }
        public void Refresh()
        {
            displayedRevision=Session.Revision;stylesDirty=true;
            if(walletMoney!=null){walletMoney.text=Session.Data.money.ToString("N0")+"원";walletEnergy.text=GameSettings.FormatEnergy(Session.Data.energyTenths);}
            if(level!=null)level.text="철검 +"+Session.Progress.swordLevel;
            if(enhanceCaption!=null)enhanceCaption.text=Session.Progress.swordLevel>=settings.maximumSwordLevel?"최대 강화":"강화하기";
            if(chanceValues[0]!=null)
            {
                var rates=Session.CurrentRates;
                bool protect=Session.HasEffect(ForgeItemEffect.Protection);
                float[] values=rates==null?null:new[]{rates.success,rates.maintain+(protect?rates.damage+rates.destroy:0),protect?0:rates.damage,protect?0:rates.destroy};
                for(int i=0;i<4;i++)chanceValues[i].text=values==null?"—":values[i].ToString("0.##")+"%";
            }
            for(int i=0;i<2;i++)
            {
                if(slotCaptions[i]==null)continue;
                var item=i<Session.Progress.armedItems.Count?settings.Item(Session.Progress.armedItems[i]):null;
                slotCaptions[i].text=item!=null?item.title.Replace(" 스크롤",""):"빈 슬롯";
                slotIcons[i].sprite=item?.icon;slotIcons[i].enabled=item?.icon!=null;
                slotCaptions[i].rectTransform.anchoredPosition=new Vector2(item?.icon!=null?43:14,-1);
                slotCaptions[i].rectTransform.sizeDelta=new Vector2(item?.icon!=null?104:127,40);
            }
            if(totemPlate!=null)totemPlate.gameObject.SetActive(Session.TotemMultiplier>1);
            if(totemStatus!=null)totemStatus.text=Session.TotemMultiplier>1?
                "토템: "+string.Join("·",(settings.totems??Array.Empty<ForgeTotemDefinition>()).Where(t=>t!=null&&Session.OwnsTotem(t.id)).Select(t=>t.title.Replace("의 토템","")))+" / 성공률 ×"+Session.TotemMultiplier.ToString("0.####") : "";
            if(costMoney!=null){costMoney.text=Session.EnhancementMoney<0?"완료":Session.EnhancementMoney.ToString("N0")+"원";costEnergy.text=Session.EnhancementEnergy<0?"—":GameSettings.FormatEnergy(Session.EnhancementEnergy);}
            if(status!=null)status.text=Session.Progress.swordLevel>=settings.maximumSwordLevel?"최고 강화에 도달했어요.":!Session.EnhancementConfigured?"강화 수치를 준비 중이에요.":Session.CanEnhance?"준비가 되면 강화하기를 눌러주세요.":"강화에 필요한 재화를 확인하세요.";
            foreach(var row in itemRows)row.Caption.text="보유 "+Session.Stock(row.Item.id)+"개"+(Session.IsArmed(row.Item.id)?" · 선택됨":"");
            foreach(var row in shopRows)row.Caption.text=row.Item.moneyPrice<0?"판매 준비 중":row.Item.moneyPrice.ToString("N0")+"원 · 보유 "+Session.Stock(row.Item.id);
            if(confirmPanel!=null&&confirmPanel.gameObject.activeSelf)
            {
                confirmIcon.sprite=settings.Item(selectedItem)?.icon;confirmIcon.enabled=confirmIcon.sprite!=null;
                confirmTitle.text=(settings.Item(selectedItem)?.title??"")+"\n"+(Session.IsArmed(selectedItem)?"사용을 해제하시겠습니까?":"사용하시겠습니까?");
                confirmHint.text=Session.IsArmed(selectedItem)?"다음 강화의 선택에서 제외해요.":Session.CanArm(selectedItem)?"다음 강화 한 번에 적용돼요.\n강화 결과와 관계없이 소모돼요.":Session.Stock(selectedItem)==0?"보유한 스크롤이 없어요.":"한 번에 서로 다른 스크롤 2개까지 선택해요.";
                confirmYes.text=Session.IsArmed(selectedItem)?"해제":"사용";
            }
            if(codexPanel!=null&&codexPanel.gameObject.activeSelf)
            {
                var m=settings.Monster(selectedMonster);var reward=m?.firstReward;detailTitle.text=m==null?"":m.RarityTitle+" · "+m.title;detailImage.sprite=m?.image;detailImage.enabled=m?.image!=null;
                detailReward.text=reward==null||!reward.configured?"최초 처치 보상을 준비 중이에요.":"";
                if(reward!=null&&reward.configured)
                {
                    if(reward.money>0)detailReward.text="돈 "+reward.money.ToString("N0")+"원";
                    if(reward.energyTenths>0)detailReward.text+=(detailReward.text.Length>0?"\n":"")+"에너지 "+GameSettings.FormatEnergy(reward.energyTenths);
                    var totem=settings.Totem(reward.totemId);
                    if(totem!=null){detailImage.sprite=totem.icon;detailImage.enabled=totem.icon!=null;detailReward.text+=(detailReward.text.Length>0?"\n":"")+totem.title+"\n강화 성공률 ×"+(1+totem.successBonus).ToString("0.##")+"\n수령 즉시 영구 적용";}
                }
                if(reward!=null&&reward.configured)foreach(var item in reward.items??Array.Empty<ForgeItemStock>())detailReward.text+="\n"+settings.Item(item.id)?.title+" ×"+item.count;
                detailClaim.text=Session.Progress.claimedRewards.Contains(selectedMonster)?"수령 완료":"보상 받기";
            }
        }
        public void SetPressed(string id){if(pressedAction==id)return;pressedAction=id;stylesDirty=true;}
        public void Handle(string id)
        {
            if(Busy)return;
            if(Modal=="energy-help"&&id!="close-panel")return;
            if(Modal=="confirm"&&id!="confirm-item"&&id!="cancel-item")return;
            if(Modal=="items"&&id!="close-panel"&&!id.StartsWith("item:"))return;
            if(Modal=="shop"&&id!="close-panel"&&!id.StartsWith("buy:"))return;
            if(Modal=="codex"&&id!="close-panel"&&id!="claim")return;
            if(id=="result-return"){if(attackResult!=null)ForgeNavigation.Go(ForgeNavigation.Forge);return;}
            if(id=="back") {ForgeNavigation.Go(page==ForgePage.Forge?ForgeNavigation.Mining:page==ForgePage.Battle&&attackResult==null?ForgeNavigation.Map:ForgeNavigation.Forge);return;}
            if(id=="close-panel"){Modal=null;if(itemsPanel!=null)itemsPanel.gameObject.SetActive(false);if(shopPanel!=null)shopPanel.gameObject.SetActive(false);if(codexPanel!=null)codexPanel.gameObject.SetActive(false);if(energyHelpPanel!=null)energyHelpPanel.gameObject.SetActive(false);Refresh();return;}
            if(id=="energy-help"){if(energyHelpPanel==null)BuildEnergyHelp();Modal="energy-help";energyHelpPanel.gameObject.SetActive(true);Refresh();return;}
            if(id=="items"||id=="shop"){if(itemsPanel==null)BuildItemPanels();Modal=id;itemsPanel.gameObject.SetActive(id=="items");shopPanel.gameObject.SetActive(id=="shop");Refresh();return;}
            if(id=="hunt"){ForgeNavigation.Go(ForgeNavigation.Map);return;}
            if(id=="codex"){ForgeNavigation.Go(ForgeNavigation.Codex);return;}
            if(id.StartsWith("stage:")){var stage=id.Substring(6);if(Session.StageCleared(stage)){ForgeNavigation.Go(ForgeNavigation.Codex);return;}if(Session.ChooseStage(stage))ForgeNavigation.Go(ForgeNavigation.Battle);return;}
            if(id.StartsWith("item:")){selectedItem=id.Substring(5);Modal="confirm";confirmPanel.gameObject.SetActive(true);Refresh();return;}
            if(id=="cancel-item"){Modal="items";confirmPanel.gameObject.SetActive(false);Refresh();return;}
            if(id=="confirm-item")
            {
                bool applied=Session.IsArmed(selectedItem)?Session.Unarm(selectedItem):Session.Arm(selectedItem);
                if(applied){Modal="items";confirmPanel.gameObject.SetActive(false);}Refresh();return;
            }
            if(id.StartsWith("buy:")){Session.Buy(id.Substring(4));Refresh();return;}
            if(id.StartsWith("monster:")){selectedMonster=id.Substring(8);if(!Session.Progress.discovered.Contains(selectedMonster))return;if(codexPanel==null)BuildCodexDetail();Modal="codex";codexPanel.gameObject.SetActive(true);Refresh();return;}
            if(id=="claim"){Session.Claim(selectedMonster);Refresh();return;}
            if(id=="enhance"&&Session.Enhance(out var result))
            {
                busyUntil=Time.unscaledTime+ForgeEnhancementFx.Duration;Refresh();
                enhancementFx.Play(result);
                status.text=result.protectedResult?"스크롤이 검을 지켰어요. 강화 유지!":result.outcome==EnhancementOutcome.Success?"강화 성공!":result.outcome==EnhancementOutcome.Damage?"손상 · 강화 단계가 1 내려갔어요.":result.outcome==EnhancementOutcome.Destroy?"파괴 · 0강 철검으로 다시 시작해요.":"강화 실패 · 단계 유지";return;
            }
            if(id=="attack"&&attackResult==null&&Session.Attack(out var hit))
            {attackResult=hit;battleRulePlate.gameObject.SetActive(false);battleOutcomePlate.gameObject.SetActive(true);attackVisualFinished=false;lastDisplayedHealth=-1;maximumHealth=hit.monster.health.ToString("0.##");attackStarted=Time.unscaledTime;busyUntil=attackStarted+1.1f;resultTitle.text="";return;}
        }
        RectTransform Panel(string name,string title)
        {
            var p=Node(Root,name,new Rect(0,0,480,854));Box(p,"Shade",new Rect(0,0,480,854),new Color(0,0,0,.84f));
            Frame(p,"Panel",new Rect(20,160,440,654));Label(p,"Title",new Rect(40,180,400,40),title,26,gold,TextAnchor.MiddleCenter);
            Button(p,"close-panel",new Rect(40,735,400,54),"뒤로가기");return p;
        }
        public Vector2 Local(Vector2 screen)
        {RectTransformUtility.ScreenPointToLocalPointInRectangle(Root,screen,null,out var p);return new Vector2(p.x+240,427-p.y);}
        public Vector2 ScreenPoint(Vector2 local)=>RectTransformUtility.WorldToScreenPoint(null,Root.TransformPoint(new Vector2(local.x-240,427-local.y)));
        Rect Bounds(RectTransform rect)
        {rect.GetWorldCorners(corners);var a=Root.InverseTransformPoint(corners[1]);var b=Root.InverseTransformPoint(corners[3]);return new Rect(a.x+240,427-a.y,b.x-a.x,a.y-b.y);}
        bool IsInModal(ActionTarget a)
        {
            if(Modal==null)return !Under(a,itemsPanel)&&!Under(a,shopPanel)&&!Under(a,codexPanel)&&!Under(a,confirmPanel)&&!Under(a,energyHelpPanel);
            var layer=Modal=="confirm"?confirmPanel:Modal=="items"?itemsPanel:Modal=="shop"?shopPanel:Modal=="energy-help"?energyHelpPanel:codexPanel;
            return Under(a,layer);
        }
        static bool Under(ActionTarget a,Transform layer)=>layer!=null&&a.Image.transform.IsChildOf(layer);
        public string ActionAt(Vector2 point)
        {
            if(Busy)return null;
            foreach(var a in actions)
            {
                if(a.Image==null||!a.Image.gameObject.activeInHierarchy||!IsInModal(a)||!a.Enabled())continue;
                bool clipped=false;
                foreach(var list in lists)if(a.Image.transform.IsChildOf(list.Content)&&!list.Area.Contains(point)){clipped=true;break;}
                if(!clipped&&Bounds(a.Image.rectTransform).Contains(point))return a.Id;
            }
            return null;
        }
        ListArea CreateList(Transform parent,string name,Rect area)
        {
            var viewport=Node(parent,name,area);viewport.gameObject.AddComponent<RectMask2D>();
            var content=Node(viewport,"Content",new Rect(0,0,area.width,area.height));var list=new ListArea{Area=area,Content=content};lists.Add(list);return list;
        }
        void SetHeight(ListArea list,float height){list.Height=height;list.Content.sizeDelta=new Vector2(list.Area.width,Mathf.Max(height,list.Area.height));}
        public void BeginScroll(Vector2 point)
        {scrolling=null;if(Modal=="confirm"||Modal=="codex")return;foreach(var list in lists)if(list.Content.gameObject.activeInHierarchy&&list.Area.Contains(point)){scrolling=list;list.Origin=list.Offset;break;}}
        public void DragScroll(float delta)
        {if(scrolling==null)return;float offset=Mathf.Clamp(scrolling.Origin-delta,0,Mathf.Max(0,scrolling.Height-scrolling.Area.height));if(Mathf.Approximately(offset,scrolling.Offset))return;scrolling.Offset=offset;scrolling.Content.anchoredPosition=new Vector2(0,offset);}
        public void EndScroll()=>scrolling=null;
        public void Wheel(Vector2 point,float delta){if(delta==0||Modal=="confirm")return;BeginScroll(point);DragScroll(delta);EndScroll();}
        RectTransform Node(Transform parent,string name,Rect r)
        {var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();t.SetParent(parent,false);t.anchorMin=t.anchorMax=t.pivot=new Vector2(0,1);t.anchoredPosition=new Vector2(r.x,-r.y);t.sizeDelta=r.size;return t;}
        Image Box(Transform parent,string name,Rect r,Color color,Sprite sprite=null)
        {
            var node=Node(parent,name,r);
            if(sprite==null&&name=="Background"&&page==ForgePage.Codex)return JournalUi.Surface(node,JournalKind.Book,Color.white);
            return JournalUi.Picture(node,color,sprite);
        }
        Image Picture(Transform parent,string name,Rect r,Sprite sprite,Color tint)
        {
            var image=Box(parent,name,r,tint,sprite);image.rectTransform.pivot=new Vector2(.5f,.5f);
            image.rectTransform.anchoredPosition=new Vector2(r.center.x,-r.center.y);image.preserveAspect=true;return image;
        }
        ForgeGlyph Glyph(Transform parent,string name,Rect r,ForgeGlyphKind kind)
        {var image=Node(parent,name,r).gameObject.AddComponent<ForgeGlyph>();image.kind=kind;image.raycastTarget=false;return image;}
        bool PaperContext(Transform parent,string name)
        {
            if(page==ForgePage.Codex)return true;
            if(name=="Money"||name=="Energy"||name=="Sword level"||name=="Page title"||name.StartsWith("Map ")||name=="Enemy name"||name=="Enemy health"||name=="Attack result"||name.StartsWith("Enhance money")||name.StartsWith("Enhance energy"))return true;
            for(var t=parent;t!=null&&t!=Root;t=t.parent)
                if(t.name=="Items panel"||t.name=="Energy help panel"||t.name=="Shop panel"||t.name=="Item confirmation"||t.name=="Codex detail"||t.GetComponent<JournalImage>() is JournalImage j&&(j.Kind==JournalKind.Sheet||j.Kind==JournalKind.Slot||j.Kind==JournalKind.Book||j.Kind==JournalKind.PaperButton))return true;
            return false;
        }
        Text Label(Transform parent,string name,Rect r,string text,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var label=Node(parent,name,r).gameObject.AddComponent<Text>();
            label.font=size>=21||name.Contains("title")||name=="Label"?JournalUi.Heading(font):font;
            label.fontSize=size;label.fontStyle=label.font==font?FontStyle.Bold:FontStyle.Normal;label.text=text;
            label.color=PaperContext(parent,name)?JournalUi.PaperText(color):color;label.alignment=align;label.raycastTarget=false;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;label.verticalOverflow=VerticalWrapMode.Truncate;return label;
        }
        Image Frame(Transform parent,string name,Rect r)
        {return JournalUi.Surface(Node(parent,name,r),name=="Workshop title"?JournalKind.Steel:name=="Panel"||name=="Confirmation card"||name=="Map legend"?JournalKind.Book:name.StartsWith("Item socket")?JournalKind.Slot:JournalKind.Sheet,Color.white);}
        Image Button(Transform parent,string action,Rect r,string text,Func<bool> enabled=null)
        {
            bool primary=action=="enhance"||action=="attack"||action=="claim"||action=="confirm-item"||action=="result-return";
            bool card=action.StartsWith("item:")||action.StartsWith("buy:")||action.StartsWith("monster:");
            bool modal=parent!=Root;
            var kind=primary?JournalKind.Primary:card?JournalKind.Slot:modal?JournalKind.PaperButton:JournalKind.Button;
            var image=JournalUi.Surface(Node(parent,action,r),kind,Color.white);
            bool icon=!card&&!primary&&r.width>=110&&(action=="back"||action=="shop"||action=="items"||action=="hunt"||action=="codex");
            float inset=icon?40:8;
            if(icon)JournalUi.Icon(image.transform,action,new Rect(10,(r.height-23)*.5f-1,23,23),JournalUi.Light);
            var caption=Label(image.transform,"Label",new Rect(inset,0,r.width-inset-8,r.height-3),text,primary&&r.width>200?28:r.width<150?18:19,primary||card||modal?JournalUi.Ink:JournalUi.Light,TextAnchor.MiddleCenter);
            caption.font=JournalUi.Heading(font);
            actions.Add(new ActionTarget{Id=action,Image=image,Caption=caption,Primary=primary,Enabled=enabled??(()=>true)});return image;
        }
    }
}
