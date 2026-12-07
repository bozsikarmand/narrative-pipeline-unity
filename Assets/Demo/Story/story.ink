// The Sunday Caller

# title: The Sunday Caller

VAR caller_name = "Myrl"
VAR played_along = false

-> ring

== ring ==
The woman upstairs is cleaning. Again. #speaker:narrator #id:ring_001
For days you knew her only by sound. #speaker:narrator #id:ring_002
Mornings: furniture shoved about. Afternoons: something heavy, lifted, set down, lifted again. #speaker:narrator #id:ring_003
At night she scrubs. Long, hard strokes, right above your bed. #speaker:narrator #id:ring_004
Other nights the broom is her weapon, jabbed into corners and under furniture, poking at something. #speaker:narrator #id:ring_018
Then a crash, like concrete blocks tipped over one by one. Then a long, slow scratching... #speaker:narrator #id:ring_019
And she shouts questions. Furious or terrified, you can't tell. Nobody ever answers. #speaker:narrator #id:ring_020
The walls in this building are thin, so some nights it sounds as if she were cleaning your flat, not hers. #speaker:narrator #id:ring_005
When she has finished the floor, she starts on the heating pipes. #speaker:narrator #id:ring_006
Three sharp knocks. Silence. Then three again. The radiator by your bed clangs with every one. #speaker:narrator #id:ring_007
Late at night, a clatter, then you hear glass marbles rolling across her floor, right above your head. #speaker:narrator #id:ring_021
On your third night you knocked back, hard, with a wooden spoon. #speaker:narrator #id:ring_008
She answered at once: three, then three again. Your rhythm, exactly. #speaker:narrator #id:ring_009
On the fifth day you went up to confront her. You rang the bell at number twelve twice. #speaker:narrator #id:ring_010
The door opened on the chain. A thin, grey woman. Her hands were red raw. #speaker:narrator #id:ring_011
You asked about the noise. Noise? She slept like a log, she said. She remembered nothing. #speaker:narrator #id:ring_022
Behind her, the whole floor was soaking wet. #speaker:narrator #id:ring_023
Since then your bathroom has smelled of chemicals. It comes up through the drain. #speaker:narrator #id:ring_012
Tonight you were nearly asleep when the knocking began. Now you lie awake, counting. One... Two... #speaker:narrator #id:ring_013
Then, just before midnight on Sunday, the phone in the hall starts to ring. #speaker:narrator #id:ring_014
Nobody has this number: you moved in nine days ago and haven't given it to anyone. #speaker:narrator #id:ring_015
The landlord never got the spare keys back from the old tenant... #speaker:narrator #id:ring_024
* [Answer the phone #id:ring_016]
    -> call
* [Let it ring #id:ring_017]
    -> let_it_ring

== let_it_ring ==
You pull the blanket over your head. #speaker:narrator #id:let_it_ring_001
The phone rings on. Upstairs, the scrubbing stops, as if she were listening too. #speaker:narrator #id:let_it_ring_002
Then you hear her voice, right above you, screaming questions. What do you want?! Who let you in?! #speaker:narrator #id:let_it_ring_006
Twenty rings. Thirty. This flat has no answering machine, so the ringing goes on and on. #speaker:narrator #id:let_it_ring_003
Three knocks on the pipe. Faster now, more rhythmic. Impatient. #speaker:narrator #id:let_it_ring_004
You get up. #speaker:narrator #id:let_it_ring_005
-> call

== call ==
You lift the receiver. The plastic is cold and damp, as if it had been left outside. #speaker:narrator #id:call_001
You hear someone breathing on the line. Slow and wet, the way people breathe through a scarf in winter. #speaker:narrator #id:call_002
Behind the breathing, another sound rises. A brush on a wet floor. Long, hard strokes. #speaker:narrator #id:call_003
The same strokes you can hear through your ceiling. Not similar. The same, stroke for stroke. #speaker:narrator #id:call_004
{caller_name}? {caller_name}, is that you? #speaker:caller #id:call_005
An old woman's voice, rasping, but now and then it cracks like a girl's. #speaker:narrator #id:call_006
Overhead, something heavy is dragged across the floor. It stops above the hall. Above you. #speaker:narrator #id:call_007
Is she at it again, up there? I can hear her from here. #speaker:caller #screenshot #id:call_008
* [Say you're {caller_name} #maxlen:40 #id:call_009]
    ~ played_along = true
    -> pretend
* [Say it's a wrong number #maxlen:40 #id:call_010]
    -> wrong_number

== pretend ==
"Yes," you say. "It's me." Your voice sounds strange in the empty hall. #speaker:narrator #id:pretend_001
Oh, thank God. They told me you'd moved out. I knew you'd never leave that flat. #speaker:caller #id:pretend_002
Are your hands still raw? You always scrubbed until they bled. #speaker:caller #id:pretend_003
You sound tired, love. Are you still cleaning? You promised me you'd stop. #speaker:caller #id:pretend_004
Upstairs, a bucket is set down. Water slops over the edge. #speaker:narrator #id:pretend_005
I told you, it doesn't come out of the boards. No matter how long you scrub. #speaker:caller #id:pretend_006
Remember what you always said? Three knocks is her. #speaker:caller #id:pretend_011
Four is the other one. And when it knocks four times, it is coming for the one below. #speaker:caller #id:pretend_012
"What doesn't?" The question is out before you can stop it. #speaker:narrator #id:pretend_007
Don't, love. Don't play games. Not tonight. #speaker:caller #id:pretend_008
The line goes quiet. #speaker:narrator #id:pretend_009
You know what it is, {caller_name}. You were there. We both were. #speaker:caller #id:pretend_010
-> the_request

== wrong_number ==
"I'm sorry," you say. "There's no {caller_name} here. You have the wrong number." #speaker:narrator #id:wrong_number_001
No. No, this is her number. I rang it every Sunday for forty years. #speaker:caller #id:wrong_number_002
Which flat are you in? #speaker:caller #id:wrong_number_003
Her voice has changed. It is careful now, the way you speak to someone on a ledge. #speaker:narrator #id:wrong_number_004
You tell her. The line goes quiet. #speaker:narrator #id:wrong_number_005
Then you're in her flat, love. Forty years she lived there. Right where you're standing. #speaker:caller #id:wrong_number_006
At the end she cleaned day and night. She said the floor would never come clean. #speaker:caller #id:wrong_number_007
Every night she went under the bed with the broom. She said they hid there. She screamed at them for hours. #speaker:caller #id:wrong_number_012
The woman upstairs was the only one who heard her. They knocked to each other on the pipe. #speaker:caller #id:wrong_number_008
Above you, the scrubbing stops. #speaker:narrator #id:wrong_number_013
On the line, the caller goes quiet. She heard it too. #speaker:narrator #id:wrong_number_014
Three knocks, then three again. So each would know the other was still there. #speaker:caller #id:wrong_number_009
She used to say: three knocks is her. Four is the other one. #speaker:caller #id:wrong_number_015
And when it knocks four times, it is coming for the one below. #speaker:caller #id:wrong_number_016
Tell me you never knocked back. #speaker:caller #id:wrong_number_017
You don't answer. #speaker:narrator #id:wrong_number_018
They took her away in the spring. She never told me what was under the bed. #speaker:caller #id:wrong_number_010
I still ring every Sunday. Nobody ever picks up. #speaker:caller #id:wrong_number_019
Above your head, someone wrings out a cloth. You hear every drop. #speaker:narrator #id:wrong_number_011
-> the_request

== the_request ==
// Two keys for the same English text: the caller speaks to {caller_name} (informal) or to a stranger (formal).
{ played_along:
    Do something for me. Go to the radiator and knock on the pipe. Three times. #speaker:caller #id:the_request_001
    Then listen. Just listen, and tell me what you hear. #speaker:caller #id:the_request_002
- else:
    Do something for me. Go to the radiator and knock on the pipe. Three times. #speaker:caller #id:the_request_011
    Then listen. Just listen, and tell me what you hear. #speaker:caller #id:the_request_012
}
You carry the phone into the bedroom, as far as the cord will reach. #speaker:narrator #id:the_request_003
The radiator is warm under your hand. It shouldn't be. The heating has been off for days. #speaker:narrator #id:the_request_004
Upstairs, everything has gone still. No brush. No bucket. Someone is waiting. #speaker:narrator #id:the_request_005
A single marble rolls across the floor above, slowly, and stops over your head. #speaker:narrator #id:the_request_010
The chemical smell is stronger in here. Your eyes water. #speaker:narrator #id:the_request_006
On the line, the caller is holding her breath. So are you. #speaker:narrator #id:the_request_007
* [Knock on the pipe #id:the_request_008]
    -> do_it
* [Hang up #id:the_request_009]
    -> hang_up

== do_it ==
You knock. Three times. The pipe rings under your knuckles. #speaker:narrator #id:do_it_001
For a moment, nothing. #speaker:narrator #id:do_it_002
Then the answer comes. Four knocks, not three. Not on the pipe. On the floor, right above your head. #speaker:narrator #id:do_it_003
The ceiling light sways on its cord. Plaster dust drifts down onto your pillow. #speaker:narrator #id:do_it_004
{ played_along:
    "There you are, {caller_name}," the voice sighs. It is no longer coming from the phone. #speaker:narrator #id:do_it_005
    It is in the room, behind you. And it is so glad you've come home. #speaker:narrator #id:do_it_006
    It has so many questions to ask you. #speaker:narrator #id:do_it_015
    You don't turn round. You find you don't want to. The floor needs cleaning, after all. #speaker:narrator #id:do_it_007
    The scrubbing starts again. Not upstairs this time. Here, under your own hands. #speaker:narrator #ending:taken #id:do_it_008
- else:
    The caller begins to whisper. #speaker:narrator #id:do_it_017
    Four. Did you count? Four. #speaker:caller #id:do_it_009
    Then it has found someone new. I'm sorry, love. I'm so sorry. #speaker:caller #id:do_it_010
    Thank you for picking up. Most people don't. #speaker:caller #id:do_it_011
    The line goes dead. Above you, a chair is set straight. Footsteps cross the room and stop. #speaker:narrator #id:do_it_012
    In the morning you climb to number twelve. She opens the door, smiling. She remembers nothing. #speaker:narrator #id:do_it_013
    Behind her, for the first time, the floor is dry. #speaker:narrator #id:do_it_016
    Later you ask the phone company about the call. There was no call. The line was cut off in the spring. #speaker:narrator #id:do_it_018
    That night, for the first time, the woman upstairs sleeps. Under your bed, something begins to scratch. #speaker:narrator #ending:hunted #id:do_it_014
}
-> END

== hang_up ==
You put the receiver down. Upstairs, the silence holds. #speaker:narrator #id:hang_up_001
Then it begins. Not scrubbing. Knocking. On the pipes, the floor, the walls, everywhere at once. #speaker:narrator #id:hang_up_002
Glass marbles pour across the floor above, hundreds of them, all rolling towards the spot above your bed. #speaker:narrator #id:hang_up_008
The radiator by your bed shakes in its brackets. #speaker:narrator #id:hang_up_003
The phone does not ring again. It doesn't need to. Upstairs, she knows you're alone now. #speaker:narrator #id:hang_up_004
Somewhere above, a bucket is kicked over. Water starts to drip through your ceiling. #speaker:narrator #id:hang_up_005
You cover your ears and wait for morning. #speaker:narrator #id:hang_up_006
At first light the knocking stops. #speaker:narrator #id:hang_up_007
Then, in your own hall, a key turns in the lock. #speaker:narrator #id:hang_up_009
Soft footsteps. Something heavy is set down outside your bedroom door. #speaker:narrator #id:hang_up_010
The handle turns. #speaker:narrator #ending:inside #id:hang_up_011
-> END
