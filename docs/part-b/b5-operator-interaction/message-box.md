---
title: Message Box
description: Ask the operator a question on the FlexPendant and run different actions for each button.
---

# ![](../../assets/icons/rc/message-box.png){ .rc-icon--title } Message Box

<span class="rc-badge">Advanced RAPID Features tab</span>
<span class="rc-badge rc-badge--fork">Fork addition</span>
<span class="rc-badge rc-badge--verified">RAPID syntax checked on IRB 1200 · RobotWare 6.10</span>

**Message Box** shows a dialog on the FlexPendant (the robot's handheld panel) with a
header, a message and up to five buttons, and waits until the operator presses one. For each
button it creates an *Actions …* input: whatever you wire there runs when that button is pressed.

[[io:Message Box]]

The *Actions* inputs appear (and disappear) as you change the *Buttons* list: one per button,
named after it (*Actions Yes*, *Actions No*).

Right-click → **Override Variable Name** adds a *Variable Name* input after *Buttons*. It
replaces the name of the variable that receives the answer, `msgBoxAnswer` by default.

## Example: an operator-driven loop

[:material-download: operator-loop.gh](../../examples/part-b/operator-loop.gh){ .md-button download="operator-loop.gh" }

<div class="rc-used" markdown>
<span>[[Message Box]]</span>
<span>[[Numeric Entry Box]]</span>
<span>[[While Loop]]</span>
<span>[[RAPID Variable]]</span>
<span>[[Assign Variable Value]]</span>
<span>[[Offset Target]]</span>
<span>[[Empty Line]]</span>
</div>

<div class="rc-canvas" markdown>
![Grasshopper definition: a While Loop repeats a Numeric Entry Box asking for a height, a MoveJ to an Offset Target at that height, and a Message Box whose No button sets again to FALSE](../../assets/images/part-b/operator-loop-canvas.png)
</div>

```
VAR bool again := TRUE;
VAR num h := 100;
LOCAL VAR btnRes msgBoxAnswer;                         ! (1)

PROC main()
    MoveAbsJ [home, [9E9, 9E9, 9E9, 9E9, 9E9, 9E9]], v200, z10, tool0\WObj:=wobj0;
    WHILE again DO                                     ! (2)
        h := UINumEntry(\Header:="Height" \Message:="Height above base in mm?"
            \InitValue:=h \MinValue:=0 \MaxValue:=300 \AsInteger);       ! (3)
        MoveJ Offs(base, 0, 0, h), v200, fine, tool0\WObj:=wobj0;
        msgBoxAnswer := UIMessageBox(\Header:="Cycle" \MsgArray:=["Run another cycle?"]
            \BtnArray:=["Yes", "No"]);                 ! (4)
        TEST msgBoxAnswer
        CASE 1:                                        ! Yes: nothing, loop again
        CASE 2:
            again := FALSE;                            ! No: end the loop
        ENDTEST
    ENDWHILE
ENDPROC
```

**Syntax checked on a Virtual Controller** (IRB 1200-5/0.9, RobotWare 6.10): the module
loads without errors. It wasn't simulated because the dialogs wait for a person to press a
button. (Generated lines are shown wrapped here.)

1. Message Box declares the variable that receives the answer (`btnRes`, the button number).
2. [[While Loop]] with the condition `again`, a [[RAPID Variable]] of type [[abb:bool]].
3. [[Numeric Entry Box]] asks for a height and stores it in `h`. A [[Move]] goes to
   [[Offset Target]] `Offs(base, 0, 0, h)`.
4. Message Box with buttons `Yes` and `No`. *Actions No* gets an [[Assign Variable Value]]
   `again := FALSE`; *Actions Yes* gets an [[Empty Line]], which writes the empty `CASE 1:`.
   Without it, *Yes* would get no `CASE` at all, which does the same thing.

## In RAPID

`UIMessageBox` shows the dialog and returns the number of the pressed button, starting at
1. `TEST … CASE … ENDTEST` runs the block that matches the number. ABB's reference:
[RAPID Instructions, Functions and Data types][abb-ifd] ([[abb:UIMessageBox]], [[abb:TEST]], [[abb:btnres]]).

The `CASE` number is the button's position in the *Buttons* list. A button with nothing wired
gets no `CASE`: pressing it just continues after `ENDTEST`. If no button has actions, no
`TEST` is written at all, only the `UIMessageBox` call.

## Several Message Boxes

Every Message Box declares its answer variable, `LOCAL VAR btnRes msgBoxAnswer;` unless you
override the name. When several Message Boxes go into the same [[RAPID Generator]], the
generator writes that declaration once, and the boxes take turns using the same variable.
That works, because each box assigns the variable right before its `TEST` reads it.

To keep the answers apart, e.g. to read one later, right-click each Message Box →
**Override Variable Name** and give it its own name:

```
LOCAL VAR btnRes answerCycle;
LOCAL VAR btnRes answerTool;
...
answerCycle := UIMessageBox(\Header:="Cycle" \MsgArray:=["Run another cycle?"] \BtnArray:=["Yes", "No"]);
```

When other Message Boxes on the canvas write the same answer variable, the component shows a
remark (a grey balloon) with their number. It can't tell which RAPID Generator each box goes
into, so ignore it when they go into different generators. A name that isn't a valid RAPID
identifier gives a warning.

## See also

[[Numeric Entry Box]] · [[While Loop]] · [[IF Statement]]
