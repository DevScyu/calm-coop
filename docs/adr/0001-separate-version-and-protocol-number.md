# Separate the version players see from the protocol number checked on join

SRMP used one build number for both. It was shown to players, and the host refused a guest whose number differed. calm-coop now has a **version** for people (0.2.0 is the first release under this scheme, and 15251 counts as 0.1) and a **protocol number** that the guest sends first when joining. The protocol number goes up by one with every release, starting at 15252. Upstream SRMP builds used numbers from 1488 to about 1620, and calm-coop 15251 sent 15251, so old and upstream builds are refused with the usual version message instead of joining with mismatched messages.

## Considered options

- **Keep one build number** (15252 and up): no code change, but players keep reading a number that looks like an SRMP build, which is the confusion this decision ends.
- **Raise the protocol number only when network messages change**: fewer forced updates, but each release needs someone to judge compatibility correctly. Rejected as error-prone for a small project.

## Consequences

- The protocol number must stay a 32-bit integer and the first field of the join message, so hosts on 15251 or upstream builds can still read it and refuse cleanly.
