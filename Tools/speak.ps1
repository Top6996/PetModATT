# speak.ps1 <folder>   Records the talking pets' original lines with Windows voices. voices.py turns them into cartoon voices.
param([string]$Folder)
Add-Type -AssemblyName System.Speech
$lines = [ordered]@{
  'hero-hello1'='Ugh. You again.'; 'hero-hello2'='Oh great. It is you.'; 'hero-hello3'='What do you want now?'
  'hero-happy1'='Bah! Happiness. How disgusting.'; 'hero-happy2'='Is that joy? Get it away from me.'; 'hero-happy3'='Fine. You may pet me. Once.'; 'hero-happy4'='Stop that. I almost smiled.'
  'hero-chat1'='Stop smiling. It is ruining my day.'; 'hero-chat2'='I hate Mondays. And all the other days.'; 'hero-chat3'='Everyone is having fun. I will fix that.'; 'hero-chat4'='Too bright. Too loud. Too happy.'; 'hero-chat5'='I had a good day once. It was awful.'; 'hero-laugh'='Heh heh heh. Wonderful. Everyone is miserable.'
  'hero-bump1'='Ow! Who put that there?'; 'hero-bump2'='Stupid wall.'; 'hero-climb1'='Stairs. Of course there are stairs.'; 'hero-climb2'='My knees hate you.'; 'hero-wait1'='Slow down! I am not your dog.'; 'hero-wait2'='Oh sure. Just leave me here.'
  'hero-fetch1'='Fine. I will get it.'; 'hero-fetch2'='Do I look like a delivery boy?'; 'hero-give1'='Here. Take your junk.'; 'hero-give2'='You are welcome. I guess.'; 'hero-meet1'='Who is this clown?'; 'hero-meet2'='Oh no. More people.'; 'hero-ask1'='Hey. Can I have that?'; 'hero-sleep1'='Finally. Peace and quiet.'
  'bunny-hello1'='Hi hi! I missed you!'; 'bunny-hello2'='Yay! Let us play!'; 'bunny-hello3'='Hello there!'
  'bunny-happy1'='Hee hee, that tickles!'; 'bunny-happy2'='More pats please!'; 'bunny-happy3'='Aww, thank you!'
  'bunny-chat1'='What a pretty day!'; 'bunny-chat2'='Do you like my hoodie?'; 'bunny-chat3'='I could really use a carrot.'; 'bunny-chat4'='You are doing great!'; 'bunny-chat5'='Hop hop hop!'
  'bunny-bump1'='Owie! My nose!'; 'bunny-bump2'='Oopsie!'; 'bunny-climb1'='Up we go!'; 'bunny-climb2'='Hup! And hup!'; 'bunny-wait1'='Wait for me!'; 'bunny-wait2'='You are so fast!'
  'bunny-fetch1'='I got it, I got it!'; 'bunny-fetch2'='On my way!'; 'bunny-give1'='Ta da! For you!'; 'bunny-give2'='Look what I found!'; 'bunny-meet1'='Ooh, a new friend!'; 'bunny-meet2'='Hi! I like your hat!'; 'bunny-ask1'='Um, may I have that, please?'; 'bunny-sleep1'='So sleepy.' }
$david = New-Object System.Speech.Synthesis.SpeechSynthesizer; $david.SelectVoice('Microsoft David Desktop'); $david.Rate = -1
$zira = New-Object System.Speech.Synthesis.SpeechSynthesizer; $zira.SelectVoice('Microsoft Zira Desktop'); $zira.Rate = 1
foreach ($k in $lines.Keys) { $s = $(if ($k -like 'hero*') { $david } else { $zira }); $s.SetOutputToWaveFile((Join-Path $Folder "$k.wav")); $s.Speak($lines[$k]); $s.SetOutputToNull() }
