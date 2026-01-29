- Add statistical summaries from the outputs of queries. Give information on what letters are the
  best for splitting (closest to 50% ratio in the remaining words).

- Encode the word chain and word counts into the database file, and see if it's any faster to
  read those from disk than calculate them on the fly. I suspect they won't be (the word list is
  only a few thousand entries, and my machine builds the word chain and word count indices in 1 and 2 ms respectively)
  but it's worth trying.

- Implement a full (both single-word and multi-word) solver.