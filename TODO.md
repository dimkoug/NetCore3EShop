# Remaining tasks

## Offers

- [ ] Email customers about abandoned carts, birthdays and vouchers
- [ ] Give loyalty groups such as Gold automatically, for example by yearly spend
- [ ] Confirm email addresses, so that referral rewards cannot be earned with made-up accounts
- [ ] A form for special prices per product (they can only be seeded)

## Shop

- [ ] Card payments: bank transfer and cash on delivery are only recorded with the order
- [ ] Set a real mail server in `.env` before opening the shop; until then emails only show at http://localhost:5083
- [ ] Public pages for blog, events, press releases and offers (still empty in the MVC shop, missing in React)
- [ ] API for blog, events and the other content
- [ ] Delete carts of visitors who never came back

## Security

- [ ] Email customers when their password or email address was changed, so that they notice if it was not them
- [ ] End the sign-in on the server when a React customer signs out; until then a stolen refresh token keeps working until
      the password changes
- [ ] Longer passwords (now 6 characters), and two-step sign-in for owners
- [ ] A content security policy for the MVC shop, like the React shop has

## Operations

- [ ] Find out why the .NET apps sometimes crash without a message: `web` once with exit code 139 after an owner signed
      in, `api` once a second after its first requests. Docker restarted both. Not reproduced in about 100 fresh starts.
      The next crash leaves a dump: see "After a crash" in the README
