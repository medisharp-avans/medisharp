import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import SpecialistScheduleCalendar from '@/components/appointments/SpecialistScheduleCalendar.vue'
import type { SpecialistScheduleInterval } from '@/types/appointment'

function mountCalendar(intervals: SpecialistScheduleInterval[] | null = [], loading = false) {
  return mount(SpecialistScheduleCalendar, {
    props: {
      visibleMonth: new Date(2026, 5, 1),
      intervals,
      loading,
    },
  })
}

describe('SpecialistScheduleCalendar', () => {
  it('toont de gekozen maand in een toegankelijke kalender-tabel', () => {
    const wrapper = mountCalendar()

    expect(wrapper.get('[data-testid="calendar-month"]').attributes('data-month')).toBe('2026-06')
    expect(wrapper.get('h2').text()).toBe('juni 2026')
    expect(wrapper.get('table caption').text()).toBe('juni 2026 - rooster van de specialist')
    expect(wrapper.findAll('th[scope="col"]')).toHaveLength(7)
  })

  it('zendt de maandwijziging uit wanneer vorige of volgende maand wordt gekozen', async () => {
    const wrapper = mountCalendar()

    await wrapper.get('[data-testid="previous-month"]').trigger('click')
    await wrapper.get('[data-testid="next-month"]').trigger('click')

    expect(wrapper.emitted('change-month')).toEqual([[-1], [1]])
  })

  it('toont een blokkade als niet beschikbaar met de tijden op desktop en mobiel', () => {
    const interval: SpecialistScheduleInterval = {
      startTime: '2026-06-02T09:30:00+02:00',
      endTime: '2026-06-02T10:30:00+02:00',
    }
    const wrapper = mountCalendar([interval])

    const desktopInterval = wrapper.get('[data-testid="unavailable-interval"]')
    const mobileInterval = wrapper.get('[data-testid="mobile-unavailable-interval"]')

    for (const renderedInterval of [desktopInterval, mobileInterval]) {
      expect(renderedInterval.text()).toContain('Niet beschikbaar')
      expect(renderedInterval.text()).toContain('09:30')
      expect(renderedInterval.text()).toContain('10:30')
    }
  })

  it('toont "Hele dag" wanneer een blokkade van 00:00 tot 00:00 loopt', () => {
    const interval: SpecialistScheduleInterval = {
      startTime: '2026-06-02T00:00:00+02:00',
      endTime: '2026-06-03T00:00:00+02:00',
    }
    const wrapper = mountCalendar([interval])

    const desktopInterval = wrapper.get('[data-testid="unavailable-interval"]')
    const mobileInterval = wrapper.get('[data-testid="mobile-unavailable-interval"]')

    for (const renderedInterval of [desktopInterval, mobileInterval]) {
      expect(renderedInterval.text()).toContain('Hele dag')
      expect(renderedInterval.text()).not.toContain('00:00')
    }
  })

  it('toont een laadstatus en verbergt de kalender zolang het rooster laadt', () => {
    const wrapper = mountCalendar(null, true)

    expect(wrapper.get('section').attributes('aria-busy')).toBe('true')
    expect(wrapper.get('[role="status"]').text()).toBe('Rooster laden…')
    expect(wrapper.find('table').exists()).toBe(false)
  })

  it('meldt alleen op mobiel wanneer er deze maand geen blokkades zijn', () => {
    const wrapper = mountCalendar([])
    const message = wrapper.get('[role="status"]')

    expect(message.text()).toBe('Geen blokkades gevonden deze maand.')
    expect(message.classes()).toContain('md:hidden')
  })
})
