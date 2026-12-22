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

- [ ] Require two-step sign-in for owners; until then every owner should turn it on
- [ ] End the sign-in on the server when a customer signs out of the MVC shop too; a stolen cookie keeps working until it
      expires or the password changes
- [ ] Remove the scripts in `wwwroot/js` that no page uses, such as the old CKEditor 4

## Operations

- [ ] Find out why the .NET apps sometimes crash without a message: `web` once with exit code 139 after an owner signed
      in, `api` once a second after its first requests. Docker restarted both. Not reproduced in about 100 fresh starts.
      The next crash leaves a dump: see "After a crash" in the README
