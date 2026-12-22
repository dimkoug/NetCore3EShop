# Remaining tasks

## Offers

- [ ] Email customers about abandoned carts, birthdays and vouchers
- [ ] Give loyalty groups such as Gold automatically, for example by yearly spend
- [ ] Confirm email addresses, so that referral rewards cannot be earned with made-up accounts
- [ ] A form for special prices per product (they can only be seeded)

## Shop

- [ ] Card payments: bank transfer and cash on delivery are only recorded with the order
- [ ] Set a real mail server in `.env` before opening the shop; until then emails only show at http://localhost:5083
- [ ] Limit how often someone can ask for a new password or place guest orders, because both send emails
- [ ] Public pages for blog, events, press releases and offers (still empty in the MVC shop, missing in React)
- [ ] API for blog, events and the other content
- [ ] One cart for both shops

## Operations

- [ ] Keep sessions outside the memory of `web`: a restart empties the MVC carts, and only one copy can run
- [ ] Find out why the .NET apps sometimes crash without a message: `web` once with exit code 139 after an owner signed
      in, `api` once a second after its first requests. Docker restarted both. Not reproduced in about 100 fresh starts.
      The next crash leaves a dump: see "After a crash" in the README
