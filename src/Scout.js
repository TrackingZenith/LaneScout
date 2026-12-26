"use strict";
// Lane Scout: sample the visible scoreboard and intro, never issue game commands.
(function(){
    var panel=$.GetContextPanel(), prior="", tick=0, prefix="[SCOUT-TEAM] ";
    var known="", ready=false, timer=0;
    function child(p,id){try{return p.FindChildTraverse(id);}catch(e){return null;}}
    function kids(p){try{return p.Children()||[];}catch(e){return [];}}
    function css(p,key){try{return !!p.BHasClass(key);}catch(e){return false;}}
    function variable(p,key){
        try{var s=$.Localize("{"+key+"}",p);
            if(s&&s.indexOf("{")<0&&s.indexOf("}")<0&&s!="(null)")return s.replace(/<[^>]*>/g,"").trim();
        }catch(e){}
        return "";
    }
    function label(p,depth) {
        if(!p||depth>4)return "";
        try{if(p.text&&p.text.indexOf("{")<0)return p.text.replace(/<[^>]*>/g,"").trim();}catch(e){}
        var a=kids(p);for(var i=0;i<a.length;i++){var t=label(a[i],depth+1);if(t)return t;}return "";
    }
    function account(p){
        if(!p)return "";
        var keys=["accountid","accountId","steamid","steamId","steamID","xuid"];
        for(var i=0;i<keys.length;i++) {
            try{
                var raw=p[keys[i]];
                if(typeof raw==="number"&&raw>4294967295)continue;
                var val=String(raw||p.GetAttributeString(keys[i],""));
                if(/^(?:7656119[0-9]{10}|[1-9][0-9]{0,9})$/.test(val))return val;
            }catch(e){}
        }
        return "";
    }
    function intro(top){
        var ids=["Team1Players","Team2Players"], list=[];
        for(var i=0;i<ids.length;i++) {
            var cards=kids(child(top,ids[i]));
            for(var j=0;j<cards.length;j++){
                var name=child(cards[j],"UserName"), photo=child(cards[j],"AvatarImage");
                var n=label(name,0),id=account(photo)||account(name);
                if(n&&id)list.push({n:n,id:id});
            }
        }
        if(list.length) {
            var line=JSON.stringify({v:2,teams:[{players:list}]});
            if(line!=known){$.Msg("[SCOUT-ROSTER] "+line);known=line;}
        }
    }
    function collect(p,arr,level){
        if(level>6)return;
        var a=kids(p);
        for(var i=0;i<a.length;i++){
            var t=a[i],n=variable(t,"s:player_name");
            if(!n&&t.paneltype==="CitadelHudTopBarPlayer")n=label(child(t,"PlayerName"),0);
            if(!n){collect(t,arr,level+1);continue;}
            var h=parseInt(variable(t,"i:hero_id")||variable(t,"d:hero_id"),10)||0;
            var lane=css(t,"LaneNum1")?1:css(t,"LaneNum4")?4:css(t,"LaneNum6")?6:0;
            arr.push({n:n,hid:h,hn:variable(t,"s:hero_name")||label(child(t,"HeroName"),0),
                id:account(t)||account(child(t,"AvatarImage"))||account(child(t,"PlayerName")),
                me:css(t,"LocalPlayer"),lane:lane,swap:css(t,"LaneSwapAvailable")});
        }
    }
    function run(){
        if(!panel||(panel.IsValid&&!panel.IsValid()))return;
        try{
            tick++;
            var side=panel.id==="TeamFriendly"?"friendly":panel.id==="TeamEnemy"?"enemy":null;
            if(side){
                if(!ready){$.Msg("[SCOUT-READY] "+side);ready=true;}
                var top=panel;
                for(var k=0;k<16&&top.GetParent();k++)top=top.GetParent();
                var prep=css(top,"GameStatePreGame")||css(top,"GameStatePreGameWait")||css(top,"PreGameHeroDraft");
                if(prep||timer<360||tick%5===0) {
                    if(side==="friendly")try{intro(top);}catch(ignored){}
                    var a=[];collect(child(panel,"PlayersContainer")||panel,a,0);
                    if(a.length===6){
                        var msg=JSON.stringify({v:2,side:side,players:a});
                        if(prior!==msg||tick%30===0){prior=msg;$.Msg(prefix+msg);}
                        timer++;
                    }else if(!a.length){prior="";timer=0;known="";}
                }
            }
        }catch(e){}
        $.Schedule(timer<360?0.25:1,run);
    }
    $.Schedule(0.12,run);
})();
