using System;using System.Collections;using System.IO;using System.Linq;using Newtonsoft.Json.Linq;using UnityEngine;
namespace CastleFight {public sealed partial class PcGame {
    IEnumerator ExerciseBattleSocial(){
        string folder=BattleLab.Arg("--pc-results",Path.Combine(Application.persistentDataPath,"battle-social-validation"));
        Directory.CreateDirectory(folder);
        raceChoice=botRaceChoice=0;series=new PcSeries(1);StartRound();
        onlineMatch=onlineStarted=true;networkSlot=0;
        yield return Action("battle.chat.open");
        Check(showBattleChat&&BattleSocialContains(BattleChatEntry.center)&&!BattleSocialContains(new Vector2(640,330)),
            "Compact text input only captures clicks inside its rectangle");
        AddBattleMessage(new JObject{["slot"]=1,["name"]="Соперник",["text"]="Удачи в бою!"});
        yield return Shot(folder,"01-battle-chat");
        yield return Action("battle.chat.close");
        Check(!showBattleChat&&battleMessages.Count==1,"Messages stay over the battle after closing the input");
        yield return Action("battle.sticker.open");
        yield return new WaitForSecondsRealtime(.24f);
        Check(showStickerPicker&&stickerDrawerProgress>.99f,"Sticker drawer finishes opening");
        yield return Shot(folder,"02-battle-sticker-drawer");
        ReceiveEmote(new JObject{["message"]=new JObject{["slot"]=0,["serial"]=1,["name"]="Вы",["id"]="knight"}});
        var first=onlineStickers[0];
        ReceiveEmote(new JObject{["message"]=new JObject{["slot"]=0,["serial"]=2,["name"]="Вы",["id"]="knight"}});
        Check(first!=null&&onlineStickers[0]!=first&&onlineStickerSerials[0]==2,"Same sticker plays again with a new serial");
        ReceiveEmote(new JObject{["message"]=new JObject{["slot"]=1,["serial"]=1,["name"]="Соперник",["id"]="goblin"}});
        Check(onlineStickers[1]?.item.id=="goblin","The other side has its own watermark");
        yield return Shot(folder,"03-battle-sticker-both-sides");
        yield return Action("sticker.close");
        builderSelected=false;
        var unit=new HumanMatch.Unit{id=1001,kind=match.BaseKinds.First(),hp=100,maxHp=100,team=0,stun=2};
        unit.effects.Add(new HumanMatch.Effect{id="BHIr",left=4,config=new JObject{["name"]="Стальная решимость"}});
        unit.effects.Add(new HumanMatch.Effect{id="A02I",left=5,sourceTeam=1,config=new JObject{["name"]="Безумие",["kind"]="debuff"}});
        match.Units.Add(unit);selectedUnit=unit.id;
        yield return new WaitForEndOfFrame();
        Check(unitBuffs.Any(b=>b.id=="effect.BHIr")&&unitDebuffs.Any(b=>b.id=="effect.A02I")&&unitDebuffs.Any(b=>b.id=="stun"),
            "Selected unit renders friendly and hostile statuses in separate cells");
        yield return Shot(folder,"04-battle-statuses");
        onlineTeamOverview=new JArray(new JObject{["income"]=16,["buildings"]=4,["army"]=9},
            new JObject{["income"]=8,["buildings"]=2,["army"]=3});
        networkSlot=1;match.CastleHp[0]=4096;match.CastleHp[1]=3520;
        Check(TeamOverview(0)==("2","3",8f.ToString("F1"),"4096")&&TeamOverview(1)==("4","9",16f.ToString("F1"),"3520"),
            "Online overview uses full authoritative totals and remaps east/west for the guest");
        yield return Action("match.teams");
        yield return Shot(folder,"05-battle-teams");
        yield return Action("info.close");
        ResetBattleSocial();
        Check(onlineStickerSerials.All(serial=>serial==-1)&&onlineStickers.All(sticker=>sticker==null),
            "A fresh battle accepts restarted sticker serials");
        Debug.Log("CF_BATTLE_SOCIAL_RESULT failures="+testFailures);
        Application.Quit(testFailures==0?0:1);
    }

    IEnumerator RecoveryWait(Func<bool> condition,string name,float seconds=25){float until=Time.realtimeSinceStartup+seconds;while(!condition()&&Time.realtimeSinceStartup<until)yield return null;Check(condition(),name);}
    IEnumerator ExerciseRecovery(){
        string folder=BattleLab.Arg("--pc-results",Path.Combine(Application.persistentDataPath,"recovery-validation"));Directory.CreateDirectory(folder);MainMenu();yield return Action("main.network");yield return Action("mode.lobby");yield return RecoveryWait(()=>directoryReady,"Directory ready");
        profileName=BattleLab.Arg("--pc-social-user");profilePassword=BattleLab.Arg("--pc-social-password");AuthenticateProfile("login");yield return WaitSocial();showNetworkProfile=false;
        var peer=new PcNetworkClient();_=peer.ConnectAsync(new Uri(directoryEndpoint));yield return RecoveryWait(()=>peer.Connected,"Second client connected");
        yield return PeerSocial(peer,new JObject{["type"]="profile_auth",["action"]="login",["name"]=BattleLab.Arg("--pc-social-peer"),["password"]=BattleLab.Arg("--pc-social-password")});
        yield return Action("network.create");yield return RecoveryWait(()=>networkSlot==0&&networkRoom!=null,"Create recovery QA room");Check(!string.IsNullOrEmpty(recoveryToken),"Server issues recovery token before load");
        Configure("fog",false);yield return RecoveryWait(()=>(bool?)networkRoom?["config"]?["fog"]==false,"Fog config synced");Configure("rounds",3);yield return RecoveryWait(()=>(int?)networkRoom?["config"]?["rounds"]==3,"Three-round series configured");
        var join=PcNetworkClient.Handshake("join",(string)networkRoom["code"],"QA peer","Human Alliance");_=peer.SendAsync(join);JObject peerJoined=null,peerVoiceInfo=null;
        float until=Time.realtimeSinceStartup+15;while(peerJoined==null&&Time.realtimeSinceStartup<until){while(peer.TryRead(out var p)){if((string)p["type"]=="joined")peerJoined=p;else if((string)p["type"]=="voice_session")peerVoiceInfo=p;}yield return null;}
        Check(peerJoined!=null,"Peer joins authoritative room");string peerToken=(string)peerJoined?["resume_token"];
        yield return RecoveryWait(()=>networkRoom?["players"]?[1]?.HasValues==true,"Both room slots present");_=peer.SendAsync(new JObject{["type"]="ready",["ready"]=true});yield return Action("network.ready");yield return RecoveryWait(()=>networkRoom["players"].All(p=>(bool?)p["ready"]==true),"Both players ready");yield return Shot(folder,"01-network-room");
        yield return Action("network.voice");yield return Action("voice.connect");yield return RecoveryWait(()=>voice!=null&&voice.Connected,"Unity joins signed voice room on VPS metal");
        float voiceUntil=Time.realtimeSinceStartup+10;while(peerVoiceInfo==null&&Time.realtimeSinceStartup<voiceUntil){while(peer.TryRead(out var vp))if((string)vp["type"]=="voice_session")peerVoiceInfo=vp;yield return null;}
        Check(peerVoiceInfo!=null,"Second participant receives private voice ticket");var otherVoiceObject=new GameObject("Isolated synthetic voice QA");var otherVoice=otherVoiceObject.AddComponent<PcVoiceSession>();
        if(peerVoiceInfo!=null)otherVoice.Connect((string)peerVoiceInfo["url"],(string)peerVoiceInfo["room"],(string)peerVoiceInfo["ticket"]);
        yield return RecoveryWait(()=>voice!=null&&voice.PeerConnected&&otherVoice.PeerConnected,"Both Unity audio sessions detect each other");if(voice!=null)voice.SendTestTone();yield return RecoveryWait(()=>otherVoice.ReceivedFrames>0,"Synthetic PCM from Unity reaches other Unity audio ring");otherVoice.SendTestTone();yield return RecoveryWait(()=>voice!=null&&voice.ReceivedFrames>0,"Synthetic audio returns through VPS relay");
        yield return Action("voice.output");Check(voice!=null&&voice.OutputMuted,"Voice output can be muted separately");Check(voice!=null&&!voice.MicrophoneEnabled&&!otherVoice.MicrophoneEnabled,"Microphones remain off until explicit user consent");yield return Shot(folder,"01b-voice-room");yield return Action("voice.close");

        yield return Action("network.start");yield return RecoveryWait(()=>versusActive&&versusPrepared,"VS appears during actual resource load and opponent wait");Check(versusLeft&&versusRight&&!onlineStarted,"Both selected faction paintings shown before server start");yield return Shot(folder,"01c-versus-wait");until=Time.realtimeSinceStartup+35;bool peerLoaded=false;while((!onlineStarted||match==null||match.Elapsed<.2f)&&Time.realtimeSinceStartup<until){while(peer.TryRead(out var p))if((string)p["type"]=="load"){peerLoaded=true;_=peer.SendAsync(new JObject{["type"]="loaded"});}yield return null;}
        Check(peerLoaded&&onlineMatch&&onlineStarted&&match.Elapsed>0,"Both clients enter authoritative battle");var oldBuilders=match.Builders.ToArray();float elapsed=match.Elapsed;var heldMatch=match;
        var oldNetwork=network;oldNetwork.InterruptTransport();yield return RecoveryWait(()=>reconnecting,"Local socket loss starts automatic recovery",8);Check(NetworkBlocked,"Orders blocked during reconnect");yield return Shot(folder,"02-reconnecting");
        yield return RecoveryWait(()=>!NetworkBlocked&&network!=oldNetwork&&onlineStarted,"Automatic resume completes after full snapshot",25);Check(ReferenceEquals(heldMatch,match)&&networkSlot==0&&match.Elapsed>=elapsed&&match.Builders.SequenceEqual(oldBuilders),"Reconnect preserves world identity, slot and both builders");yield return Shot(folder,"03-resumed");
        peer.Dispose();yield return RecoveryWait(()=>peerWaiting,"Opponent loss shows waiting overlay",8);Check(NetworkBlocked&&peerDeadline-Time.realtimeSinceStartup<=90,"Native ninety-second grace enforced");float frozen=match.Elapsed;yield return new WaitForSecondsRealtime(1);Check(Mathf.Abs(match.Elapsed-frozen)<.2f,"Authoritative battle pauses during hold");yield return Shot(folder,"04-waiting-peer");
        var resume=PcNetworkClient.Handshake("resume","","QA peer","Human Alliance");resume["token"]=peerToken;peer=new PcNetworkClient(resume);_=peer.ConnectAsync(new Uri(directoryEndpoint));yield return RecoveryWait(()=>!NetworkBlocked,"Other client resumes existing battle",20);yield return Shot(folder,"05-peer-restored");
        yield return Action("battle.voice.open");Check(showVoicePanel&&voice!=null&&voice.Connected&&voice.PeerConnected,"Square voice icon opens live audio in battle");yield return Shot(folder,"05a-battle-voice");yield return Action("voice.close");
        yield return Action("battle.chat.open");Check(showBattleChat&&!showStickerPicker,"Dedicated chat button opens separate panel");battleChat="Проверка удобного чата";yield return Action("battle.chat.send");yield return RecoveryWait(()=>roomMessages.Any(m=>(string)m["text"]=="Проверка удобного чата"),"Battle chat delivered");yield return Shot(folder,"05b-battle-chat");yield return new WaitForSecondsRealtime(.7f);string longChat=string.Join(" ",Enumerable.Repeat("Длинное сообщение в бою без обрезания текста.",5)).Substring(0,180);battleChat=longChat;yield return Action("battle.chat.send");yield return RecoveryWait(()=>roomMessages.Any(m=>(string)m["text"]==longChat),"Maximum length chat arrives and scrolls with measured row height");yield return Shot(folder,"05c-long-chat");yield return Action("battle.chat.close");yield return Action("battle.sticker.open");LoadStickerCatalog();stickerPack=1;string emote=stickerPacks[1].items[0].id;yield return Action("sticker.0");yield return RecoveryWait(()=>onlineEmoteId==emote,"Native battle sticker received from server");yield return Shot(folder,"06-battle-emote");
        foreach(string challenge in new[]{"five_pillars","no_legends","mixed_army"})progression.Complete(challenge,123);Check(progression.Buy(MemePackId,out _)||progression.Owned(MemePackId),"QA buys meme pack using isolated token wallet");
        yield return new WaitForSecondsRealtime(5.1f);stickerPack=stickerPacks.Count-1;yield return Action("sticker.0");yield return RecoveryWait(()=>onlineEmoteId=="local_meme_naga","Purchased meme broadcasts through actual battle server");yield return Shot(folder,"06b-battle-meme");
        yield return new WaitForSecondsRealtime(.7f);SendNetwork(new JObject{["type"]="chat",["text"]="QA_FINISH_1"});yield return RecoveryWait(()=>page==Page.Result,"Real server castle destruction opens victory screen",25);Check(match.Winner==0&&series.Wins[0]==1&&!series.Finished&&onlineBattleStats.Count==2,"Authoritative round victory, score and statistics");yield return Shot(folder,"07-victory");yield return Action("result.stats");Check(resultDetails,"Detailed statistics toggle");yield return Shot(folder,"08-statistics");
        yield return Action("result.again");Check(onlineDecision,"Next-round choice waits for opponent");yield return Shot(folder,"09-wait-next-round");_=peer.SendAsync(new JObject{["type"]="next_round"});until=Time.realtimeSinceStartup+35;peerLoaded=false;while((page!=Page.Match||series.Round!=2||!onlineStarted)&&Time.realtimeSinceStartup<until){while(peer.TryRead(out var p))if((string)p["type"]=="load"){peerLoaded=true;_=peer.SendAsync(new JObject{["type"]="loaded"});}yield return null;}
        Check(peerLoaded&&series.Round==2&&series.Wins[0]==1&&page==Page.Match,"Both decisions advance original series without losing score");
        yield return new WaitForSecondsRealtime(.7f);SendNetwork(new JObject{["type"]="chat",["text"]="QA_FINISH_2"});yield return RecoveryWait(()=>page==Page.Result,"Second castle destruction ends series");Check(series.Finished&&series.Wins[0]==2,"Best-of-three winner from source score");yield return Shot(folder,"10-series-victory");
        yield return Action("result.again");_=peer.SendAsync(new JObject{["type"]="next_round"});until=Time.realtimeSinceStartup+35;while((page!=Page.Match||!onlineStarted||series.Wins[0]!=0)&&Time.realtimeSinceStartup<until){while(peer.TryRead(out var p))if((string)p["type"]=="load")_=peer.SendAsync(new JObject{["type"]="loaded"});yield return null;}
        Check(page==Page.Match&&series.Round==1&&series.Wins[0]==0,"Rematch resets series only after both agree");yield return new WaitForSecondsRealtime(.7f);SendNetwork(new JObject{["type"]="chat",["text"]="QA_FINISH_1"});yield return RecoveryWait(()=>page==Page.Result,"Rematch finishes through authority");yield return Action("result.menu");_=peer.SendAsync(new JObject{["type"]="next_round"});yield return RecoveryWait(()=>page==Page.Network&&networkRoom!=null&&!onlineMatch,"Any change-race choice returns both to same room");yield return RecoveryWait(()=>networkSlot==0&&networkRoom?["players"]!=null&&networkRoom["players"].All(p=>(bool?)p["ready"]==false),"Room ownership retained and readiness reset");yield return Shot(folder,"11-return-room");
        yield return new WaitForSecondsRealtime(.8f);SocialRequest("matches");yield return WaitSocial();Check((qaSocialReply!=null)&&HasNetworkProfile,"Profile remains authenticated across recovery and results");
        // Failure paths use the same overlay and explicit server rejection; never restart a match.
        onlineMatch=true;recoveryToken="invalid";reconnecting=true;retryDeadline=Time.realtimeSinceStartup-1;TickRecovery();Check(page==Page.Main&&!onlineMatch&&!NetworkBlocked,"Expired recovery exits cleanly without fake victory");
        peer.Dispose();Destroy(otherVoiceObject);yield return Shot(folder,"12-return-main");
        File.WriteAllText(Path.Combine(folder,"recovery-verification.json"),new JObject{["status"]=testFailures==0?"PASS":"FAIL",["checks"]=testChecks,["failures"]=testFailures,["build"]=Version}.ToString());Debug.Log("CF_RECOVERY_TARGETED_"+(testFailures==0?"PASS":"FAIL")+" checks="+testChecks.Count);Application.Quit(testFailures==0?0:1);
    }
}}
