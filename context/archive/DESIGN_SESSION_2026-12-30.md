# Design Session 2026-12-30 — Raw Notes

> Frozen history — extracted 2026-12-31 from `WORKING_DESIGN_SESSION.md` (deleted in the same restructure) per `RESTRUCTURE_PLAN.md` §4. Preserved verbatim — the user's voice is history, not to be paraphrased away. Do not edit; `git log` is the source of truth (convention C6).

---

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
