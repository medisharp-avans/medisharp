const currency = new Intl.NumberFormat('nl-NL', {
    style: 'currency',
    currency: 'EUR',
})

export function formatAmount(amount: number): string {
    return currency.format(amount)
}