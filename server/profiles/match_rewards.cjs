'use strict';
const modes=new Set(['bot','challenge','pvp','party']);
function amount(seconds,outcome,mode){
 if(!modes.has(mode)||!Number.isFinite(seconds)||seconds<180||seconds>86400||![-1,0,1].includes(outcome))return 0;
 const network=mode==='pvp'||mode==='party';
 const finish=outcome===1?(network?80:50):outcome===0?(network?45:30):(network?35:20);
 return finish+Math.min(30,Math.floor(seconds/60))*6;
}
function day(now){return new Date(now+3*3600000).toISOString().slice(0,10);}
function grant(user,id,seconds,outcome,mode,now=Date.now()){
 if(typeof id!=='string'||!/^[a-f0-9]{32}$/.test(id)||!modes.has(mode)||!Number.isFinite(seconds)||seconds<0||seconds>86400||![-1,0,1].includes(outcome))throw Error('Некорректный результат боя');
 user.match_rewards ||= [];
 const existing=user.match_rewards.find(receipt=>receipt.id===id);
 if(existing)return {awarded:0,receipt:existing};
 let paid=amount(seconds,outcome,mode),daily=0;
 if(paid>0&&outcome===1&&user.daily_win!==day(now)){daily=100;paid+=daily;user.daily_win=day(now);}
 const receipt={id,amount:paid,daily,mode,duration:Math.floor(seconds),outcome,at:now};
 user.coins=(user.coins||0)+paid;user.match_rewards.push(receipt);user.match_rewards=user.match_rewards.slice(-10000);
 user.last_match_reward=receipt;
 return {awarded:paid,receipt};
}
module.exports={amount,day,grant};
