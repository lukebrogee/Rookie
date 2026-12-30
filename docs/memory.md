# Memory

Rookie keeps a list of short facts about you and includes it with every request, so a new chat knows what an earlier one was told.

## How It Works

1. Your message is answered as usual. The system prompt includes the saved facts.
2. After the reply, a second request asks the model for lasting facts in **your message only**. Replies, search results and web pages are never read for facts, so a web page cannot plant a memory. Text you paste into a message does count.
3. New facts are saved, and "Memory saved" appears under the reply.

This covers facts about you and basic talking points such as your projects and interests. It does not summarize past chats.

## Privacy

- Facts from messages sent with search **off** are private: they are only given to the model while search is off.
- Saying a private fact again with search on makes it public.
- Other facts are in the prompt while the model can search. It is told to leave personal details out of queries, but that is not guaranteed.
- Last names saved in memory are removed from search queries.
- Messages that mention passwords, keys and the like are filtered as a backstop. Do not rely on it.
- Anyone who can open Rookie can read the memories.

## Controls

In Settings: view, add, forget one, forget all, or turn memory off. Forgetting a fact does not remove it from the chat where you said it.

## Limits

- At most 50 facts of up to 200 characters. When the list is full, new ones are not saved.
- Only exact repeats are detected. A reworded or changed fact is added beside the old one; delete the old one in Settings.
- Memories and the on/off switch are saved in the database ([database.md](database.md)). If it cannot be read, Rookie replies without memories and does not search.
- Each message costs one extra model request after the reply.

## Changing the Wording

The extraction instruction is in `Memories/MemoryExtractor.cs`. With `qwen3.5:4b` and temperature 0 it caught 9 of 9 test messages containing facts and saved nothing from 8 without (2026-12-27). Small rewordings lost facts, and listing already-known facts made the model invent new ones. Retest after changing the wording or the model.
