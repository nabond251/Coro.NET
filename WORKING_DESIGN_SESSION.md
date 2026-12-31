meh, I feel like we're not getting much of anywhere, but maybe that's just the cofveve talking

some issues I have with current state of the things

one, I get that Coro.NET/Coroutine.cs have multiple CreateAsync overrides for sync/async x do/return. but I muchly dislike the multiple nullable body variants in StartAsync, some of which are not even used. there might have been some point at which consolidating Start down to one method made sense, but as things currently stand the start process is still repeated in three different places. I'd almost rather StartAsync and friends be moved back into their respective CreateAsyncs. If there's any deduplication to be done, maybe employ something like strategy pattern rather than what is being done now.

two, I'm not sure I like what I'm seeing with Coro.NET/CoroutineScope.cs trying to drive a coroutine to completion - maybe I just don't understand how a scope is supposed to work. But I'd think the ping-pong should be what drives the scope as well as the coros in the scope. anyway, there's likely to be multiple resumes needed to get a whole coro finished, beyond the two or so currently happening in the scope.

there might be other iscues. I'm still looking through the changes.

Also there might be some trimming/splitting of CONTEXT.md should happen, to keep the relevant bits front and center and not gobble up too much of the window when reading it. still trying to figure out how to make this work best on my 3080ti.

---------

ok, found other thing - do not like cts is mutable in Coro.NET/CoroutineScope.cs - should be a more ctor-first way of doing this; also style pref, don't like leading underscores

---------

hey great so I killed some of your previous edits, along with some stuff from the other chat. oops. and by killed I mean stashed. so maybe take a look at latest stash to see what got killed. don't do anything with it yet, just be aware. also, another "finding" if you will - think we should maybe consider pulling the static creator methods out to a proper static class - that might make the TYield vs TY confusion less confusing. just a thought. chew on this and don't do anything with it yet, the styling chat is still contemplating its navel. [NOTE - this all is probably stale at this point]

---------

so here's another one - I dislike my ctors doing anything more than assigning args to fields. ctors should be cheap and simple. I'd like the Create factories to run the body. But the coro is needed as first arg to body and it obviously doesn't exist yet. thought - extract a separate implementation of IYielder out of the coro impl, create that in the factory, invoke the body with it, and pass task from invocation (and possibly also the yielder) into the coro ctor

---------

Alright, full picture now. Here's the triage:

## Live vs. stale

| Issue | Status |
|---|---|
| **1. StartAsync duplication / nullable body variants** | **Live.** Three `Start*` helpers still repeat the ~40-line tail. Still the worst offender in `Coroutine.cs`. |
| **2. CoroutineScope pump loop driving coros to completion** | **Live.** `Launch` (lines 97–100) still pumps with `default` resumes. Design question, not just a code smell. |
| **3. CTS mutability in CoroutineScope** | **Live.** `cts` is a non-readonly field, swapped via object initializer in `Create(CancellationToken)` (lines 45–48). Not ctor-first. |
| **4. Leading underscores** | **Mostly stale.** Search confirms zero `_\w+` fields in `Coro.NET/*.cs` — the code already follows this. But there's a stale comment on line 248 referencing `_disposed` when the field is `disposed`. |
| **5. CONTEXT.md trimming** | **Live.** Meta-issue, still valid. |
| **6. 3080ti / context window** | **Ongoing meta-concern.** Related to #5. |

## Connections

**Issue 1 ↔ Finding #3 (ctor/IYielder refactor):** These are the same refactor. The extracted-IYielder / factory-runs-body change normalizes all four body shapes into `Func<IYielder<TYield,TResume>, TResume?, Task>`, then one shared start path handles channel creation, coroutine construction, first-yield read, and error handling. The strategy pattern you mentioned is exactly this: normalize the body shape first, then deduplicate the tail. The three `Start*` methods collapse into one.

**Issue 2 (scope pump loop):** This is a design decision, not just a code fix. Current `Launch` pumps with `default` resumes until the body finishes — but that's the driver's job, not the scope's. If we remove the pump loop, `Launch` needs a different completion model:
- Option A: `Launch` starts the coro and returns the handle; the caller drives it; the scope just tracks cancellation/disposal.
- Option B: `Launch` starts the coro and returns a Task that completes when the body finishes, but the body is driven by a caller-provided resume strategy (not `default`).
- Option C: `Launch` stays as-is but the pump loop is documented as a "fire-and-forget with default resumes" convenience, not the intended pattern.

This is your call — I'm not assuming.

**Issue 3 (CTS mutability):** Straightforward fix. Make `cts` readonly, add a ctor that takes `CancellationToken` (or `CancellationTokenSource`), have the factories call the ctor. The object initializer hack goes away.

## Proposed order

1. **Issue 3 (CTS mutability)** — quick, isolated, no design decisions.
2. **Issue 1 + Finding #3 (StartAsync dedup via extracted-IYielder / strategy pattern)** — the big refactor, but it's one change, not two.
3. **Issue 2 (scope pump loop)** — needs your design call first.
4. **Issue 4 (stale comment)** — trivial, fold into whichever commit touches CoroutineScope.
5. **Issue 5 (CONTEXT.md trimming)** — meta, can happen anytime.

Which thread do you want pulled first? Or do you want to adjudicate Issue 2's design before we start?

----------

looks like this is turning into something of a working design session.  other items while I'm thinking of them - 

I want Coro.NET/Coroutine.cs to be like the BCL Channel.  Just like Channel has a producer ChannelWriter and a consumer ChannelReader, Coroutine has a producer CoroutineYielder Coro.NET/IYielder.cs and a consumer CoroutineResumer Coro.NET/IResumable.cs .   Matter of fact it might be just as well to rename these interfaces accordingly.  So I would want Coro.NET/Coroutine{TYield,TResume}.cs to implement both these producer and consumer interfaces, just as Channel implements both its producer and consumer interfaces.  Also helps we have a similar factory thing going to Channel.  So that is potentially a big lift, might be good to just stay the course and start with IYielder etc.  More just giving the shape of the long term vision here.

o yeah, that's the other one.  you know I kind of like the tuple of handle + result we get out of the create methods.  think it represents a real, meaningful abstraction in this system.  just not quite sure what to call it, maybe step.  would kind of pair with task somewhat.  course then that means I'm going to want to find a struct counterpart like valuetask for efficiency purposes.

might also want this step return to be something we get from resumeasync proper.  I realize the handle part don't do squat in the resume context since well, that's what we're resuming to begin with, but hear me out -

I'm entertaining the notion we have a couple of flavors of coro running around.  the one we have going right now always has the same yield type throughout, and the same resume type; but we can yield a response channel out and that response be of a variable type.  in that case we kind of invert the whole async/await structure - await can handle different types, so would this.  so the handle/resumable/coroutineresumer would be able to take on a variety of diffent channel content types, get spit back each resume, and a new step get kicked off with the specific type of that step's input.  not sure just how well this will all work in practice, how easy to switch between the same type throughout model and this variable type step model, but I like the idea.  in theory.

----------

try taking all this and somehow dumping it in context.