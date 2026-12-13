using System.Collections;
using System.Collections.Generic;
using System.Linq;
using IUPoker.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace IUPoker.UI
{
    public sealed class PokerTableScene : MonoBehaviour
    {
        private readonly Color felt = new Color(.025f,.29f,.15f);
        private readonly Color gold = new Color(.78f,.60f,.28f);
        private readonly Color dark = new Color(.025f,.035f,.04f);
        private readonly List<Text> board = new List<Text>();
        private readonly Text[] seatLabels = new Text[6];
        private readonly Text[,] seatCards = new Text[6,2];
        private readonly List<PokerPlayer> players = new List<PokerPlayer>();
        private PokerTable table;
        private Text potText,statusText,chipsText,betInfoText;
        private Button foldButton,checkCallButton,raiseButton,allInButton,nextButton;
        private int dealerSeat=-1;
        private int handNumber;
        private int smallBlind=10,bigBlind=20;
        private bool tournamentOver;
        private bool busy;
        private const int StartChips=5000;

        private void Start(){Build();CreatePlayers();StartHand();}

        private void Build()
        {
            var canvasObject=new GameObject("IU Poker Canvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(Image));
            var canvas=canvasObject.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvasObject.GetComponent<Image>().color=new Color(.018f,.025f,.035f);
            var scaler=canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1080,1920); scaler.matchWidthOrHeight=.5f;
            if(EventSystem.current==null)new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
            var root=canvasObject.GetComponent<RectTransform>();

            MakeText(root,"IU POKER",new Vector2(.5f,.965f),new Vector2(600,64),38,gold,FontStyle.Bold);
            MakeText(root,"TEXAS HOLD’EM",new Vector2(.5f,.928f),new Vector2(500,34),17,new Color(.78f,.82f,.84f),FontStyle.Bold);
            MakeText(root,"MESA PRIVADA  •  6 JOGADORES",new Vector2(.5f,.900f),new Vector2(600,28),12,new Color(.48f,.58f,.57f),FontStyle.Normal);

            var shadow=MakeOval(root,"Sombra da mesa",new Vector2(.5f,.535f),new Vector2(1030,1110),new Color(0,0,0,.55f));
            shadow.anchoredPosition+=new Vector2(0,-18);
            var rail=MakeOval(root,"Borda premium",new Vector2(.5f,.545f),new Vector2(1030,1110),new Color(.34f,.22f,.10f));
            var tablePanel=MakeOval(root,"Mesa de poker",new Vector2(.5f,.545f),new Vector2(990,1070),new Color(.055f,.075f,.07f));
            var feltPanel=MakeOval(root,"Feltro verde",new Vector2(.5f,.545f),new Vector2(940,1020),new Color(.025f,.255f,.155f));
            MakeOval(feltPanel,"Centro do feltro",new Vector2(.5f,.5f),new Vector2(760,820),new Color(.03f,.285f,.17f));
            MakeText(feltPanel,"IU",new Vector2(.5f,.52f),new Vector2(240,140),104,new Color(1,1,1,.055f),FontStyle.Bold);

            var positions=new[]{new Vector2(.18f,.20f),new Vector2(.13f,.76f),new Vector2(.5f,.86f),new Vector2(.87f,.76f),new Vector2(.82f,.20f),new Vector2(.5f,.10f)};
            for(int i=0;i<6;i++)
            {
                var seat=MakePanel(feltPanel,"Assento "+(i+1),positions[i]+new Vector2(0,.035f),new Vector2(270,118),new Color(.018f,.045f,.045f,.94f));
                var avatar=MakeOval(seat,"Avatar",new Vector2(.18f,.55f),new Vector2(76,76),i==0?new Color(.72f,.48f,.19f):new Color(.16f,.22f,.25f));
                MakeText(avatar,i==0?"EU":(i+1).ToString(),new Vector2(.5f,.5f),new Vector2(70,70),22,Color.white,FontStyle.Bold);
                seatLabels[i]=MakeText(seat,i==0?"VOCÊ":"JOGADOR "+i,new Vector2(.64f,.67f),new Vector2(170,36),14,i==0?gold:Color.white,FontStyle.Bold);
                MakeText(seat,"●  ONLINE",new Vector2(.64f,.30f),new Vector2(160,26),10,new Color(.40f,.78f,.57f),FontStyle.Bold);
                for(int c=0;c<2;c++)
                    seatCards[i,c]=MakeCard(feltPanel,"■",positions[i]+new Vector2((c==0?-.038f:.038f),i==0?.105f:-.075f),new Vector2(67,94),false);
            }

            var potPlate=MakePanel(feltPanel,"Placa do pote",new Vector2(.5f,.635f),new Vector2(300,66),new Color(.015f,.07f,.055f,.92f));
            potText=MakeText(potPlate,"POTE  0",new Vector2(.5f,.5f),new Vector2(290,58),24,new Color(.96f,.83f,.48f),FontStyle.Bold);
            for(int i=0;i<5;i++)board.Add(MakeCard(feltPanel,"?",new Vector2(.5f+(i-2)*.092f,.49f),new Vector2(82,116),false));
            statusText=MakeText(feltPanel,"AGUARDANDO SUA JOGADA",new Vector2(.5f,.355f),new Vector2(650,46),16,new Color(.93f,.91f,.80f),FontStyle.Bold);

            var info=MakePanel(root,"Painel de informações",new Vector2(.5f,.205f),new Vector2(950,104),new Color(.045f,.06f,.07f));
            chipsText=MakeText(info,"SUAS FICHAS  5.000",new Vector2(.27f,.62f),new Vector2(420,42),20,gold,FontStyle.Bold);
            betInfoText=MakeText(info,"BLINDS 10 / 20  •  MÃO 1",new Vector2(.73f,.62f),new Vector2(440,42),15,Color.white,FontStyle.Bold);
            var controls=MakePanel(root,"Controles de ação",new Vector2(.5f,.092f),new Vector2(980,230),new Color(.035f,.047f,.058f));
            foldButton=MakeButton(controls,"FOLD",new Vector2(.13f,.57f),new Color(.55f,.12f,.15f),OnFold);
            checkCallButton=MakeButton(controls,"CHECK",new Vector2(.375f,.57f),new Color(.13f,.32f,.52f),OnCheckCall);
            raiseButton=MakeButton(controls,"RAISE",new Vector2(.625f,.57f),new Color(.10f,.43f,.26f),OnRaise);
            allInButton=MakeButton(controls,"ALL-IN",new Vector2(.87f,.57f),new Color(.60f,.34f,.10f),OnAllIn);
            nextButton=MakeButton(root,"PRÓXIMA MÃO",new Vector2(.5f,.025f),gold,StartHand);nextButton.gameObject.SetActive(false);
        }

        private void CreatePlayers()
        {
            players.Clear();
            players.Add(new PokerPlayer("human","VOCÊ",StartChips));
            for(int i=1;i<6;i++)players.Add(new PokerPlayer("bot"+i,"JOGADOR "+i,StartChips));
            table=new PokerTable(players,10,20);
        }

        private static Sprite circleSprite;
        private static Sprite roundedSprite;
        private Sprite ShapeSprite(bool oval)
        {
            if(oval && circleSprite!=null)return circleSprite;
            if(!oval && roundedSprite!=null)return roundedSprite;
            const int n=128;var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);tex.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float px=(x+.5f)/n,py=(y+.5f)/n;bool inside;
                if(oval){float dx=(px-.5f)/.48f,dy=(py-.5f)/.48f;inside=dx*dx+dy*dy<=1f;}
                else{float dx=Mathf.Abs(px-.5f)-.43f,dy=Mathf.Abs(py-.5f)-.43f;inside=(dx<=0&&dy<=0)||(dx>0&&dy>0&&dx*dx+dy*dy<=.07f*.07f)|| (dx>0&&dy<=0)||(dy>0&&dx<=0);}
                tex.SetPixel(x,y,inside?Color.white:Color.clear);
            }
            tex.Apply();var sprite=Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f),100);
            if(oval)circleSprite=sprite;else roundedSprite=sprite;return sprite;
        }
        private RectTransform MakeOval(RectTransform parent,string name,Vector2 anchor,Vector2 size,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var rt=go.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=anchor;rt.sizeDelta=size;
            var img=go.GetComponent<Image>();img.sprite=ShapeSprite(true);img.color=color;img.type=Image.Type.Simple;return rt;
        }
        private RectTransform MakePanel(RectTransform parent,string name,Vector2 anchor,Vector2 size,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var rt=go.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=anchor;rt.sizeDelta=size;
            var img=go.GetComponent<Image>();img.sprite=ShapeSprite(false);img.color=color;return rt;
        }
        private Text MakeText(RectTransform parent,string value,Vector2 anchor,Vector2 size,int fontSize,Color color,FontStyle style)
        {
            var go=new GameObject("Text "+value,typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
            var rt=go.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=anchor;rt.sizeDelta=size;
            var t=go.GetComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("Arial.ttf");t.text=value;t.fontSize=fontSize;t.color=color;t.fontStyle=style;t.alignment=TextAnchor.MiddleCenter;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Overflow;return t;
        }
        private Text MakeCard(RectTransform parent,string value,Vector2 anchor,Vector2 size,bool face)
        {
            var panel=MakePanel(parent,"Carta",anchor,size,face?Color.white:new Color(.045f,.095f,.15f));
            var t=MakeText(panel,value,new Vector2(.5f,.5f),size,28,face?CardColor(value):new Color(.92f,.76f,.42f),FontStyle.Bold);
            t.resizeTextForBestFit=true;t.resizeTextMinSize=16;t.resizeTextMaxSize=32;return t;
        }
        private Color CardColor(string value)=>value.Contains("♥")||value.Contains("♦")?new Color(.78f,.08f,.10f):new Color(.08f,.08f,.09f);
        private Button MakeButton(RectTransform parent,string label,Vector2 anchor,Color color,UnityEngine.Events.UnityAction action)
        {
            var go=new GameObject(label,typeof(RectTransform),typeof(Image),typeof(Button));go.transform.SetParent(parent,false);
            var rt=go.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=anchor;rt.sizeDelta=new Vector2(220,92);
            var image=go.GetComponent<Image>();image.sprite=ShapeSprite(false);image.color=color;
            var b=go.GetComponent<Button>();b.targetGraphic=image;b.onClick.AddListener(action);
            var t=MakeText(rt,label,new Vector2(.5f,.5f),new Vector2(210,80),16,Color.white,FontStyle.Bold);t.resizeTextForBestFit=true;t.resizeTextMinSize=12;t.resizeTextMaxSize=18;return b;
        }

        private void StartHand()
        {
            StopAllCoroutines();busy=false;
            if(tournamentOver)
            {
                foreach(var player in players)player.Chips=StartChips;
                handNumber=0;smallBlind=10;bigBlind=20;dealerSeat=-1;tournamentOver=false;
            }
            if(players.Count(p=>p.Chips>0)<2 || players[0].Chips<=0)
            {
                tournamentOver=true;
                statusText.text=players[0].Chips<=0?"FIM DE JOGO • VOCÊ FICOU SEM FICHAS":"TORNEIO ENCERRADO";
                nextButton.GetComponentInChildren<Text>().text="NOVA PARTIDA";
                nextButton.gameObject.SetActive(true);
                SetActions(false);
                return;
            }
            if(handNumber>0 && handNumber%5==0){smallBlind*=2;bigBlind*=2;}
            handNumber++;
            dealerSeat=NextLiveSeat(dealerSeat);
            table=new PokerTable(players,smallBlind,bigBlind);
            table.StartHand(dealerSeat);
            for(int i=0;i<5;i++)ShowCard(board[i],"?");
            for(int s=0;s<6;s++)
            {
                seatLabels[s].text=players[s].DisplayName+"  •  "+players[s].Chips.ToString("N0")+(s==dealerSeat?"  (D)":"");
                for(int c=0;c<2;c++)ShowCard(seatCards[s,c],s==0?"?":"■");
            }
            for(int c=0;c<2;c++)ShowCard(seatCards[0,c],players[0].HoleCards[c].ToString());
            nextButton.GetComponentInChildren<Text>().text="NOVA MÃO";
            nextButton.gameObject.SetActive(false);SetActions(false);UpdateTableUI();
            statusText.text="Cartas distribuídas • Pré-flop";
            ContinueTurns();
        }

        private int NextLiveSeat(int from)
        {
            for(int offset=1;offset<=players.Count;offset++)
            {
                int seat=(from+offset)%players.Count;
                if(players[seat].Chips>0)return seat;
            }
            return 0;
        }

        private void ContinueTurns()
        {
            if(table.IsHandComplete){FinishHand();return;}
            if(table.CurrentPlayerIndex==0){SetActions(true);UpdateActionLabels();statusText.text="Sua vez • "+StreetName();return;}
            if(!busy)StartCoroutine(BotTurnLoop());
        }

        private IEnumerator BotTurnLoop()
        {
            busy=true;SetActions(false);
            while(!table.IsHandComplete && table.CurrentPlayerIndex!=0)
            {
                int index=table.CurrentPlayerIndex;PokerPlayer p=players[index];
                statusText.text=p.DisplayName+" está pensando…";yield return new WaitForSeconds(Random.Range(.65f,1.25f));
                PlayerActionType action;int raiseTo;
                DecideBotAction(index,out action,out raiseTo);
                try{table.ApplyAction(index,action,raiseTo);}
                catch(System.Exception)
                {
                    int call=table.GetCallAmount(index);
                    PlayerActionType safeAction=call==0?PlayerActionType.Check:(p.Chips<=call?PlayerActionType.AllIn:PlayerActionType.Call);
                    table.ApplyAction(index,safeAction);
                }
                UpdateTableUI();
                yield return new WaitForSeconds(.35f);
            }
            busy=false;
            if(table.IsHandComplete)FinishHand();
            else if(table.CurrentPlayerIndex==0){SetActions(true);UpdateActionLabels();statusText.text="Sua vez • "+StreetName();}
            else ContinueTurns();
        }

        private void DecideBotAction(int index,out PlayerActionType action,out int raiseTo)
        {
            PokerPlayer p=players[index];int call=table.GetCallAmount(index);raiseTo=0;
            float strength=EstimateStrength(p);
            if(call==0)
            {
                if(strength>.82f && table.CanRaise(index) && p.Chips>table.GetMinimumRaiseTo()-p.CurrentBet && Random.value<.28f)
                {action=PlayerActionType.Raise;raiseTo=table.GetMinimumRaiseTo();}
                else action=PlayerActionType.Check;
                return;
            }
            float price=(float)call/Mathf.Max(1,p.Chips+call);
            if(price>.42f && strength<.62f){action=PlayerActionType.Fold;return;}
            if(p.Chips<=call){action=PlayerActionType.AllIn;return;}
            if(strength>.88f && table.CanRaise(index) && p.Chips>table.GetMinimumRaiseTo()-p.CurrentBet && Random.value<.22f)
            {action=PlayerActionType.Raise;raiseTo=table.GetMinimumRaiseTo();return;}
            action=PlayerActionType.Call;
        }

        private float EstimateStrength(PokerPlayer p)
        {
            int a=(int)p.HoleCards[0].Rank,b=(int)p.HoleCards[1].Rank;
            float value=(a+b)/28f;
            if(a==b)value+=.32f;
            if(p.HoleCards[0].Suit==p.HoleCards[1].Suit)value+=.08f;
            if(Mathf.Abs(a-b)<=2)value+=.06f;
            if(table.CommunityCards.Count>=3)
            {
                var all=p.HoleCards.Concat(table.CommunityCards).ToList();
                try{value=Mathf.Max(value,(int)PokerHandEvaluator.EvaluateBest(all).Category/8f+.25f);}catch{}
            }
            return Mathf.Clamp01(value);
        }

        private void OnFold(){if(busy||table.IsHandComplete||table.CurrentPlayerIndex!=0)return;ApplyHumanAction(PlayerActionType.Fold);}
        private void OnCheckCall()
        {
            if(busy||table.IsHandComplete||table.CurrentPlayerIndex!=0)return;
            int call=table.GetCallAmount(0);ApplyHumanAction(call==0?PlayerActionType.Check:players[0].Chips<=call?PlayerActionType.AllIn:PlayerActionType.Call);
        }
        private void OnAllIn(){if(busy||table.IsHandComplete||table.CurrentPlayerIndex!=0||players[0].Chips<=0)return;ApplyHumanAction(PlayerActionType.AllIn);}
        private void OnRaise()
        {
            if(busy||table.IsHandComplete||table.CurrentPlayerIndex!=0)return;
            int call=table.GetCallAmount(0);
            if(players[0].Chips<=call){ApplyHumanAction(PlayerActionType.AllIn);return;}
            if(!table.CanRaise(0)){statusText.text="Não há adversário com fichas para pagar um aumento.";return;}
            int to=table.GetMinimumRaiseTo();int needed=to-players[0].CurrentBet;
            if(needed>players[0].Chips)ApplyHumanAction(PlayerActionType.AllIn);
            else ApplyHumanAction(PlayerActionType.Raise,to);
        }
        private void ApplyHumanAction(PlayerActionType action,int raiseTo=0)
        {
            SetActions(false);
            try{table.ApplyAction(0,action,raiseTo);}
            catch(System.Exception ex){statusText.text=ex.Message;SetActions(true);return;}
            UpdateTableUI();
            if(table.IsHandComplete)FinishHand();else ContinueTurns();
        }

        private void FinishHand()
        {
            busy=false;SetActions(false);
            for(int s=1;s<6;s++)for(int c=0;c<2;c++)ShowCard(seatCards[s,c],players[s].Folded?"■":players[s].HoleCards[c].ToString());
            for(int i=0;i<table.CommunityCards.Count;i++)ShowCard(board[i],table.CommunityCards[i].ToString());
            var winners=players.Where(p=>!p.Folded).ToList();
            if(winners.Count==1)
                statusText.text=(winners[0].Id=="human"?"VOCÊ VENCEU":"VENCEDOR: "+winners[0].DisplayName)+" • adversários desistiram";
            else if(winners.Count>1 && table.CommunityCards.Count==5)
            {
                var ranked=winners.Select(p=>new{Player=p,Value=PokerHandEvaluator.EvaluateBest(p.HoleCards.Concat(table.CommunityCards))}).OrderByDescending(x=>x.Value).ToList();
                var best=ranked[0].Value;
                var tied=ranked.Where(x=>x.Value.CompareTo(best)==0).Select(x=>x.Player.DisplayName).ToArray();
                statusText.text=(tied.Contains("VOCÊ")?"VOCÊ VENCEU":"VENCEDOR: "+string.Join(" / ",tied))+" • "+best.Category;
            }
            else statusText.text="Mão encerrada.";
            UpdateTableUI();nextButton.gameObject.SetActive(true);
        }

        private void UpdateActionLabels()
        {
            int call=table.GetCallAmount(0);
            checkCallButton.GetComponentInChildren<Text>().text=call==0?"PASSAR":"PAGAR "+call.ToString("N0");
            raiseButton.GetComponentInChildren<Text>().text=table.CanRaise(0)?"AUMENTAR "+table.GetMinimumRaiseTo().ToString("N0"):"AUMENTAR";
            allInButton.GetComponentInChildren<Text>().text="ALL-IN "+players[0].Chips.ToString("N0");
        }
        private void UpdateTableUI()
        {
            potText.text="POTE  "+table.Pot.ToString("N0");
            chipsText.text="SUAS FICHAS  "+players[0].Chips.ToString("N0");
            betInfoText.text="BLINDS "+smallBlind.ToString("N0")+" / "+bigBlind.ToString("N0")+"   •   MÃO "+handNumber+" • "+StreetName();
            for(int s=0;s<6;s++)
            {
                var p=players[s];seatLabels[s].text=p.DisplayName+"  •  "+p.Chips.ToString("N0")+(s==dealerSeat?"  (D)":"")+(p.Chips==0&&!p.AllIn?"  •  OUT":p.Folded?"  •  FOLD":p.AllIn?"  •  ALL-IN": "");
                seatLabels[s].color=s==table.CurrentPlayerIndex?gold:Color.white;
                if(s==0)for(int c=0;c<2;c++)ShowCard(seatCards[s,c],p.HoleCards[c].ToString());
            }
            for(int i=0;i<table.CommunityCards.Count;i++)ShowCard(board[i],table.CommunityCards[i].ToString());
        }
        private string StreetName()
        {
            switch(table.Street){case BettingStreet.PreFlop:return "PRÉ-FLOP";case BettingStreet.Flop:return "FLOP";case BettingStreet.Turn:return "TURN";case BettingStreet.River:return "RIVER";default:return "SHOWDOWN";}
        }
        private void SetActions(bool enabled){foldButton.interactable=enabled;checkCallButton.interactable=enabled;raiseButton.interactable=enabled;allInButton.interactable=enabled&&players[0].Chips>0;}
        private void ShowCard(Text target,string value)
        {
            target.text=value;target.color=value=="?"||value=="■"?new Color(.96f,.78f,.40f):CardColor(value);var image=target.transform.parent.GetComponent<Image>();if(image!=null)image.color=value=="?"||value=="■"?new Color(.045f,.095f,.15f):Color.white;
            target.transform.localScale=Vector3.zero;StartCoroutine(Flip(target));
        }
        private IEnumerator Flip(Text target)
        {
            float t=0;while(t<.14f){t+=Time.deltaTime;target.transform.localScale=Vector3.Lerp(Vector3.zero,Vector3.one,Mathf.Clamp01(t/.14f));yield return null;}
            target.transform.localScale=Vector3.one;
        }
    }
}