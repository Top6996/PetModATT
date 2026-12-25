# cb/Scripts/python voicelines.py <work folder> <output folder> <bunny|hero>     Natural voices with the open-source Chatterbox model.
# The starting voices (ref-*.wav) are blends of synthetic voices, not a real person. The best of several takes is kept.
import sys,os,re,json,wave,difflib,numpy as np
LINES=dict(bunny=dict(
 hello=["Hi! Oh, I missed you!","Yay, you're here! Let's go play!","Hey you! I was waiting!"],
 happy=["Hehe, that tickles!","Aww, more pats please!","Mmm, that's so nice.","You're the best, you know that?"],
 chat=["It's such a pretty day, isn't it?","Do you like my hoodie? It's super comfy.","I could really go for a carrot right now.","You're doing amazing, by the way!","I wonder what's over that hill.","I like it when it's just us."],
 bump=["Ow! My nose!","Oopsie! Didn't see that."],climb=["Okay, up we go!","Phew, so many stairs!"],wait=["Hey, wait for me!","Slow down, my legs are short!"],
 fetch=["I'll get it! I'll get it!","On my way!"],give=["Ta-da! This is for you!","Look what I found!"],meet=["Ooh, a new friend! Hi!","Hello there! I love your outfit!"],ask=["Um, excuse me. Could I have that, please?"],sleep=["I'm so sleepy. Just five minutes."],
 danger=["Wait, something's coming! Be careful!","I don't like that thing. Stay close to me!"],hurt=["Oh no, you're hurt! Are you okay?","Please be careful. I don't want to lose you."],night=["It's getting dark. Stay close, okay?"],morning=["Good morning! Did you sleep well?"],
 work=["You're so strong! Keep going!","Wow, you're really good at that!"],gaze=["Why are you staring at me? You're making me blush!","Do I have something on my face?"],friend=["Hey, I know you! You're my friend's friend!"],back=["You came back! I thought about you the whole time!"],home=["Ahh, home sweet home."],
 guard=["Leave it to me! I'll keep watch!"],alarm=["Hey! Someone's here!","Um, we have a visitor!"],level=["I feel like we're getting really close!"],outfit=["Ta-da! What do you think of my new outfit?","Does this look cute on me?"],more=["Ooh, there's another one! I'll get it!"],lonely=["Hey, are you still there?"],high=["Whoa, we're really high up!"]),
 hero=dict(
 hello=["Ugh. You again.","Oh, great. It's you.","What do you want now?"],
 happy=["Stop it. I almost smiled.","Is that joy? Get it away from me.","Fine. You may pet me. Once.","This changes nothing between us."],
 chat=["Everyone is having fun. I should fix that.","Too bright. Too loud. Too happy.","I had a good day once. It was awful.","I hate Mondays. And every other day.","You know what I love? Silence.","I'm not grumpy. This is just my face."],
 bump=["Ow! Who put that there?","Stupid wall."],climb=["Stairs. Of course there are stairs.","My knees hate you."],wait=["Slow down! I'm not your dog!","Oh sure, just leave me here."],
 fetch=["Fine. I'll get it.","Do I look like a delivery boy?"],give=["Here. Take your junk.","You're welcome. I guess."],meet=["Who's this clown?","Oh no. More people."],ask=["Hey. Give me that. Please, or whatever."],sleep=["Finally. Peace and quiet."],
 danger=["Something ugly is coming. No, not you.","Heads up. We've got trouble."],hurt=["Hey! Don't die. I'd have to find a new human.","You're bleeding. That's bad, right?"],night=["Finally, it's dark. Much better."],morning=["Oh joy. The sun is back."],
 work=["Look at you, working. Adorable.","You missed a spot."],gaze=["What are you looking at?","Take a picture. It lasts longer."],friend=["Oh. This one again."],back=["You were gone a long time. Not that I noticed."],home=["Home. The least terrible place."],
 guard=["Fine. Nobody gets past me."],alarm=["Hey! We've got company!","Intruder. Want me to insult them?"],level=["I hate to say it, but I'm starting to like you."],outfit=["Who dressed me? I look ridiculous.","Not a word about this outfit."],more=["There's another one. Of course there is."],lonely=["Hello? Did you fall asleep?"],high=["Don't look down. Actually, do. Then jump."],
 fight=["You are going down.","Let's get this over with."],win=["Was that supposed to be hard?","Told you. Next!"],lose=["This isn't over.","I let you win."],attack=["Take this!","Hah!"],hit=["Ow! Seriously?","Ugh!"],fly=["I hate heights. Why are we flying?"],fuse=["What did you do to me?"],bye=["Finally. Goodbye.","Don't miss me too much."],
 laugh=["Ha, ha, ha! Wonderful! Everyone is miserable!"]))
if __name__=='__main__':
    W,OUT,who=sys.argv[1:4]; import torch,torchaudio.functional as F
    from chatterbox.tts import ChatterboxTTS
    m=ChatterboxTTS.from_pretrained(device='cuda' if torch.cuda.is_available() else 'cpu'); m.prepare_conditionals(os.path.join(W,f'ref-{who}.wav'),exaggeration=.62)
    mos=torch.hub.load('tarepan/SpeechMOS:v1.2.0','utmos22_strong',trust_repo=True); os.makedirs(OUT,exist_ok=True); log={}
    set_=dict(bunny=dict(exaggeration=.68,cfg_weight=.42,temperature=.8),hero=dict(exaggeration=.6,cfg_weight=.38,temperature=.78))[who]; pitch=dict(bunny=1.06,hero=.955)[who]
    for kind,texts in LINES[who].items():
        for i,text in enumerate(texts):
            name=f'{who}-{kind}'+(str(i+1) if kind!='laugh' else ''); best=None
            if os.path.exists(os.path.join(OUT,name+'.wav')): continue
            words=len(text.split())
            for take in range(3):
                torch.manual_seed(100*take+i+int(os.environ.get('SEED','0'))); a=m.generate(text,**set_).cpu()[0]; e=a.unfold(0,480,240).pow(2).mean(1).sqrt(); live=(e>e.max()*.025).nonzero()[:,0]; a=a[max(0,int(live[0])*240-700):int(live[-1])*240+1900]
                sec=len(a)/m.sr; score=float(mos(a[None],m.sr)); ok=words*.14<sec<words*.62+1.6
                if best is None or (ok,score)>(best[0],best[1]): best=(ok,score,a,sec)
            ok,score,a,sec=best; a=F.resample(a,int(m.sr*pitch),32000).numpy().astype(float); a-=a.mean(); a/=np.percentile(np.abs(a),99.6); a=np.tanh(a*.95); a=a/np.abs(a).max()*.8; n=len(a); a*=np.minimum(1,np.arange(n)/250)*np.minimum(1,np.arange(n)[::-1]/1200)
            with wave.open(os.path.join(OUT,name+'.wav'),'wb') as w: w.setparams((1,2,32000,0,'NONE','')); w.writeframes((a*32767).round().astype('<i2').tobytes())
            print(f'{name:16s} natural {score:.2f}/5  {sec:.1f}s {"" if ok else "ODD LENGTH"} {text}',flush=True)
