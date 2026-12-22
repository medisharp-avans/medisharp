<script setup lang="ts">
// Formulierbasis voor AFS-01a. Invoer bestaat alleen zolang deze pagina geopend is.
// Catalogus en opslaan gebruiken afzonderlijke API-services.
import { computed, reactive, ref, watch, onMounted, onUnmounted } from 'vue'
import { useLookup } from '@/composables/forms/useLookup'
import { getSpecialisms, getTreatments } from '@/services/treatmentCatalog'
import { createReferral, findReferralPatients, getReferralOptions } from '@/services/referrals'
import { referralFieldLabels, type ReferralPatient, type TreatmentCodeDTO } from '@/types/referrals'
import { RouterLink, useRouter } from 'vue-router'
import BaseButton from '@/components/elements/BaseButton.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import SearchableSelect from '@/components/forms/SearchableSelect.vue'
import TextAreaField from '@/components/forms/TextAreaField.vue'
import SearchableMultiSelect from '@/components/forms/SearchableMultiSelect.vue'

const draft = reactive({
  specialism: '',
  treatmentCode: '',
  bsn: '',
  patientFirstName: '',
  patientNamePrefix: '',
  patientLastName: '',
  patientPostalCode: '',
  patientHouseNumber: '',
  patientPhoneNumber: '',
  patientEmailAddress: '',
  reasonForReferral: '',
  medicalInformation: '',
  medication: '',
  allergies: '',
  urgency: 'Regulier',
})

const attachments = ref<File[]>([])
const lookingUpPatient = ref(false)
const lookupMessage = ref('')
const lookupFailed = ref(false)
const lookupAttempt = ref(0)
const patients = ref<ReferralPatient[]>([])

const patientName = (patient: ReferralPatient) =>
  [patient.patientFirstName, patient.patientNamePrefix, patient.patientLastName]
    .filter(Boolean)
    .join(' ')
// Patients with the same name get their BSN added, so the text in the field points to one patient.
const patientLabel = (patient: ReferralPatient) =>
  patients.value.filter((other) => patientName(other) === patientName(patient)).length > 1
    ? `${patientName(patient)} (BSN ${patient.bsn})`
    : patientName(patient)
const {
  text: nameQuery,
  options: patientOptions,
  selected: chosenPatient,
} = useLookup(
  patients,
  (patient) => patient.bsn,
  patientLabel,
  (patient) => `${patient.patientPostalCode} ${patient.patientHouseNumber}`,
)
const bsnError = ref('')
const saveMessage = ref('')
const invalidFields = ref<string[]>([])
let matchedBsn: string | undefined

watch(
  [nameQuery, lookupAttempt],
  ([value], _, onCleanup) => {
    // Choosing a suggestion puts its name in the field; that is not a new search.
    if (chosenPatient.value) {
      selectPatient(chosenPatient.value.bsn)
      return
    }
    const query = value.trim()
    lookingUpPatient.value = false
    lookupMessage.value = ''
    lookupFailed.value = false
    patients.value = []
    if (!query) return

    // Wacht kort op de volgende toetsaanslag en annuleer oudere zoekopdrachten.
    const request = new AbortController()
    const timer = setTimeout(() => void lookupPatients(query, request.signal), 300)
    onCleanup(() => {
      clearTimeout(timer)
      request.abort()
    })
  },
  { flush: 'sync' },
)

watch(
  () => draft.bsn,
  (bsn) => {
    bsnError.value = ''
    if (invalidFields.value.includes('bsn')) {
      invalidFields.value = invalidFields.value.filter((field) => field !== 'bsn')
      if (!invalidFields.value.length) saveMessage.value = ''
    }
    if (matchedBsn && matchedBsn !== bsn) {
      draft.patientFirstName = ''
      draft.patientNamePrefix = ''
      draft.patientLastName = ''
      draft.patientPostalCode = ''
      draft.patientHouseNumber = ''
      draft.patientPhoneNumber = ''
      draft.patientEmailAddress = ''
      matchedBsn = undefined
      lookupMessage.value = ''
    }
  },
  { flush: 'sync' },
)

/** Past de zoekrespons alleen toe zolang die nog bij de ingevoerde naam hoort. */
async function lookupPatients(query: string, signal: AbortSignal) {
  lookingUpPatient.value = true
  lookupMessage.value = 'Patiëntgegevens ophalen…'
  try {
    const result = await findReferralPatients(query, signal)
    if (signal.aborted) return
    patients.value = result.patients
    lookupMessage.value = result.patients.length
      ? 'Kies de juiste patiënt uit de resultaten.'
      : 'Geen patiënt gevonden. Vul de gegevens in om een patiënt aan te maken bij opslaan.'
    if (result.hasMore) {
      lookupMessage.value =
        'De eerste 5 resultaten worden getoond. Er zijn meer resultaten. Typ meer van de naam om gerichter te zoeken.'
    }
  } catch (error) {
    if (!signal.aborted) {
      lookupFailed.value = true
      lookupMessage.value = error instanceof Error ? error.message : 'Zoeken is mislukt.'
    }
  } finally {
    if (!signal.aborted) lookingUpPatient.value = false
  }
}

function selectPatient(bsn: string) {
  const patient = patients.value.find((match) => match.bsn === bsn)
  if (!patient) return
  draft.bsn = patient.bsn
  matchedBsn = patient.bsn
  draft.patientFirstName = patient.patientFirstName
  draft.patientNamePrefix = patient.patientNamePrefix ?? ''
  draft.patientLastName = patient.patientLastName
  draft.patientPostalCode = patient.patientPostalCode
  draft.patientHouseNumber = patient.patientHouseNumber
  draft.patientPhoneNumber = patient.patientPhoneNumber ?? ''
  draft.patientEmailAddress = patient.patientEmailAddress
  lookupMessage.value = 'Patiënt gekozen. Controleer de ingevulde gegevens.'
  validateBsn()
}

const attachmentError = ref('')
/** Valideert de selectie lokaal, zodat de gebruiker een fout direct kan corrigeren. */
function selectAttachments(event: Event) {
  const input = event.target as HTMLInputElement
  const selected = Array.from(input.files ?? [])
  attachmentError.value = ''
  if (
    selected.length > 5 ||
    selected.some(
      (file) =>
        file.size === 0 || file.size > 10 * 1024 * 1024 || !/\.(pdf|jpe?g|png)$/i.test(file.name),
    ) ||
    selected.reduce((sum, file) => sum + file.size, 0) > 25 * 1024 * 1024
  ) {
    attachments.value = []
    input.value = ''
    attachmentError.value =
      'Kies maximaal 5 PDF-, JPG- of PNG-bestanden, maximaal 10 MB per bestand en 25 MB samen.'
    return
  }
  attachments.value = selected
}
const saving = ref(false)
const saved = ref(false)
const router = useRouter()

/** Controleert het formaat bij verlaten van het veld, na selectie en bij opslaan. */
function validateBsn() {
  bsnError.value = draft.bsn && !/^[0-9]{9}$/.test(draft.bsn) ? 'Vul een BSN van 9 cijfers in.' : ''
}

function fieldError(field: string) {
  return invalidFields.value.includes(field)
    ? `Controleer het veld ${referralFieldLabels[field]}.`
    : undefined
}
/** Bewaart de invoer bij een fout en wist de patiëntgegevens na bevestigde opslag. */
async function saveReferral() {
  if (saving.value || saved.value || attachmentError.value || lookingUpPatient.value) return
  saveMessage.value = ''
  invalidFields.value = []
  const blank = Object.entries(draft)
    .filter(
      ([key, value]) => !['patientPhoneNumber', 'patientNamePrefix'].includes(key) && !value.trim(),
    )
    .map(([key]) => key)
  if (blank.length) {
    invalidFields.value = blank
    saveMessage.value = 'Vul alle verplichte velden in.'
    return
  }
  validateBsn()
  if (bsnError.value) {
    invalidFields.value = ['bsn']
    saveMessage.value = bsnError.value
    return
  }
  if (!/^[0-9]{4} ?[A-Za-z]{2}$/.test(draft.patientPostalCode.trim())) {
    invalidFields.value = ['patientPostalCode']
    saveMessage.value = 'Vul een postcode in met 4 cijfers en 2 letters, bijvoorbeeld 1234 AB.'
    return
  }
  saving.value = true
  try {
    const result = await createReferral({ ...draft }, attachments.value)
    if (result.saved) {
      saved.value = true
      attachments.value = []
      nameQuery.value = ''
      Object.keys(draft).forEach((key) => {
        draft[key as keyof typeof draft] = ''
      })
      // Back to the overview with the two actions; it shows the confirmation.
      await router.push({
        name: 'Referrals',
        state: { referralSaved: result.planned ? 'planned' : 'open' },
      })
    } else {
      saveMessage.value = result.message
      invalidFields.value = result.fields.filter((key) => key in referralFieldLabels)
    }
  } finally {
    saving.value = false
  }
}

const specialties = ref<string[]>([])
// The text in the searchable selects; the draft only gets a value when the text is exactly one option.
const specialismText = ref('')
const urgencyText = ref(draft.urgency)
const urgencyOptions = ['Regulier', 'Urgent'].map((value) => ({ key: value, value }))
watch(urgencyText, (text) => {
  draft.urgency = urgencyOptions.some((option) => option.value === text) ? text : ''
})
const treatmentText = ref('')
const specialismOptions = computed(() =>
  specialties.value.map((name) => ({ key: name, value: name })),
)
watch(specialismText, (text) => {
  draft.specialism = specialties.value.includes(text) ? text : ''
})
watch(treatmentText, (text) => {
  draft.treatmentCode = treatments.value.some((treatment) => treatment.code === text) ? text : ''
})
const loadingSpecialties = ref(false)
const specialtyError = ref('')
const controller = new AbortController()

async function loadSpecialties() {
  loadingSpecialties.value = true
  specialtyError.value = ''
  try {
    specialties.value = await getSpecialisms(controller.signal)
  } catch {
    if (!controller.signal.aborted) {
      specialtyError.value = 'De specialismen konden niet worden geladen. Probeer het opnieuw.'
    }
  } finally {
    loadingSpecialties.value = false
  }
}
const medicationOptions = ref<string[]>([])
const allergyOptions = ref<string[]>([])
const optionsError = ref('')
async function loadOptions() {
  optionsError.value = ''
  try {
    const options = await getReferralOptions(controller.signal)
    medicationOptions.value = options.medication
    allergyOptions.value = options.allergies
  } catch {
    if (!controller.signal.aborted) {
      optionsError.value = 'De medicatie en allergieën konden niet worden geladen.'
    }
  }
}
onMounted(() => {
  void loadSpecialties()
  void loadOptions()
})
const treatments = ref<TreatmentCodeDTO[]>([])
const treatmentOptions = computed(() =>
  treatments.value.map((treatment) => ({
    key: treatment.code,
    value: treatment.code,
    description: treatment.description,
  })),
)
const loadingTreatments = ref(false)
const treatmentError = ref('')
let treatmentController: AbortController | undefined

// Annuleer oudere aanvragen zodat een trage respons nooit een nieuwere keuze overschrijft.
async function loadTreatments() {
  treatmentController?.abort()
  draft.treatmentCode = ''
  treatmentText.value = ''
  treatments.value = []
  treatmentError.value = ''
  loadingTreatments.value = false
  if (!draft.specialism) return
  const request = new AbortController()
  treatmentController = request
  loadingTreatments.value = true
  try {
    const result = await getTreatments(draft.specialism, request.signal)
    if (!request.signal.aborted) treatments.value = result
  } catch {
    if (!request.signal.aborted) {
      treatmentError.value = 'De behandelingen konden niet worden geladen. Probeer het opnieuw.'
    }
  } finally {
    if (!request.signal.aborted) loadingTreatments.value = false
  }
}
watch(() => draft.specialism, loadTreatments, { flush: 'sync' })
onUnmounted(() => {
  controller.abort()
  treatmentController?.abort()
})

const fieldsetClasses = 'min-w-0 rounded-2xl border border-gray-200 bg-white p-4 shadow-xs sm:p-6'
</script>

<template>
  <section class="mx-auto max-w-5xl space-y-6 pb-8" aria-labelledby="referral-create-title">
    <div class="space-y-4">
      <RouterLink
        :to="{ name: 'Referrals' }"
        class="inline-flex min-h-11 items-center gap-2 rounded-lg text-sm font-medium text-blue-700 hover:underline focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 focus-visible:ring-offset-2"
      >
        <span aria-hidden="true">←</span>
        Terug naar verwijsbrieven
      </RouterLink>
      <div class="flex flex-wrap items-center gap-3">
        <h2 id="referral-create-title" class="text-2xl leading-tight font-semibold sm:text-3xl">
          Nieuwe verwijzing
        </h2>
        <span class="rounded-full bg-blue-50 px-3 py-1 text-sm font-medium text-blue-800">
          In voorbereiding
        </span>
      </div>
      <p class="max-w-2xl text-base leading-6 text-gray-600">
        Vul de gegevens in die de specialist nodig heeft om de verwijzing te beoordelen. Het
        ziekenhuis plant de afspraak.
      </p>
      <div class="rounded-xl border border-blue-200 bg-blue-50 px-4 py-3 text-sm text-blue-900">
        Gebruik alleen fictieve patiëntgegevens in deze ontwikkelomgeving.
      </div>
    </div>

    <!-- Voorkom ook bij Enter dat de browser gegevens via een formulier-URL verstuurt. -->
    <form v-if="!saved" class="space-y-6" autocomplete="off" @submit.prevent="saveReferral">
      <div
        v-if="saveMessage"
        role="alert"
        class="rounded-xl border border-red-700 bg-red-50 p-4 text-red-900"
      >
        <p>{{ saveMessage }}</p>
        <ul v-if="invalidFields.length" class="mt-2 list-disc pl-5">
          <li v-for="field in invalidFields" :key="field">
            Controleer: {{ referralFieldLabels[field] }}
          </li>
        </ul>
      </div>
      <fieldset :disabled="saving" :aria-busy="saving" class="min-w-0 space-y-6">
        <p class="text-sm text-gray-600">
          Voornaam, achternaam en BSN zijn verplicht. Tussenvoegsel, telefoonnummer en bijlagen zijn
          optioneel.
        </p>

        <fieldset :class="fieldsetClasses">
          <legend class="px-2 text-lg font-semibold">Patiëntgegevens</legend>
          <div class="mb-5">
            <SearchableSelect
              id="patient-name"
              v-model="nameQuery"
              label="Eigen patiënt zoeken op voor- of achternaam"
              :options="patientOptions"
              :maxlength="200"
              allow-free-text
            />
            <p v-if="lookupMessage" role="status" class="mt-1 text-sm text-gray-700">
              {{ lookupMessage }}
            </p>
            <BaseButton
              v-if="lookupFailed"
              class="mt-2"
              variant="secondary"
              @click="lookupAttempt++"
            >
              Opnieuw zoeken
            </BaseButton>
          </div>
          <div class="grid grid-cols-1 gap-5 sm:grid-cols-2">
            <BaseInput
              id="patient-first-name"
              v-model="draft.patientFirstName"
              label="Voornaam"
              :error="fieldError('patientFirstName')"
              :maxlength="100"
              autocomplete="off"
              required
            />
            <BaseInput
              id="patient-name-prefix"
              v-model="draft.patientNamePrefix"
              label="Tussenvoegsel (optioneel)"
              :error="fieldError('patientNamePrefix')"
              :maxlength="100"
              autocomplete="off"
            />
            <BaseInput
              id="patient-last-name"
              v-model="draft.patientLastName"
              label="Achternaam"
              :error="fieldError('patientLastName')"
              :maxlength="100"
              autocomplete="off"
              required
            />
            <BaseInput
              id="patient-bsn"
              v-model="draft.bsn"
              label="BSN"
              inputmode="numeric"
              hint="Neem alle cijfers over, inclusief eventuele nullen aan het begin."
              :error="bsnError || fieldError('bsn')"
              autocomplete="off"
              required
              @focusout="validateBsn"
            />
            <BaseInput
              id="patient-postal-code"
              v-model="draft.patientPostalCode"
              label="Postcode"
              hint="Bijvoorbeeld 1234 AB."
              :error="fieldError('patientPostalCode')"
              :maxlength="12"
              autocomplete="off"
              required
            />
            <BaseInput
              id="patient-house-number"
              v-model="draft.patientHouseNumber"
              label="Huisnummer"
              hint="Voeg een eventuele toevoeging toe, bijvoorbeeld 12A."
              :maxlength="10"
              :error="fieldError('patientHouseNumber')"
              autocomplete="off"
              required
            />
            <BaseInput
              id="patient-phone"
              v-model="draft.patientPhoneNumber"
              label="Telefoonnummer (optioneel)"
              type="tel"
              :maxlength="20"
              :error="fieldError('patientPhoneNumber')"
              autocomplete="off"
            />
            <BaseInput
              id="patient-email"
              v-model="draft.patientEmailAddress"
              label="E-mailadres"
              type="email"
              :maxlength="254"
              :error="fieldError('patientEmailAddress')"
              autocomplete="off"
              required
            />
          </div>
        </fieldset>

        <fieldset :class="fieldsetClasses">
          <legend class="px-2 text-lg font-semibold">Verwijzing</legend>
          <div class="space-y-5">
            <div class="grid grid-cols-1 gap-5 sm:grid-cols-2">
              <SearchableSelect
                id="referral-specialty"
                v-model="specialismText"
                label="Specialisme"
                placeholder="Zoek of kies een specialisme"
                :options="specialismOptions"
                :disabled="loadingSpecialties || specialties.length === 0"
                :error="fieldError('specialism')"
                required
              />
              <SearchableSelect
                id="referral-treatment"
                v-model="treatmentText"
                label="Behandeling en behandelcode"
                placeholder="Zoek op behandeling of code"
                :options="treatmentOptions"
                :disabled="loadingTreatments || treatments.length === 0"
                :error="fieldError('treatmentCode')"
                required
              />
            </div>
            <div id="specialty-status" role="status" class="text-sm text-gray-700">
              <p v-if="loadingSpecialties">Specialismen laden…</p>
              <template v-else-if="specialtyError">
                <p>{{ specialtyError }}</p>
                <BaseButton class="mt-2" variant="secondary" @click="loadSpecialties"
                  >Opnieuw proberen</BaseButton
                >
              </template>
              <p v-else-if="specialties.length === 0">
                Er zijn momenteel geen specialismen beschikbaar.
              </p>
            </div>
            <div id="treatment-choice-hint" role="status" class="text-sm text-gray-600">
              <p v-if="!draft.specialism">Kies eerst een specialisme.</p>
              <p v-else-if="loadingTreatments">Behandelingen laden…</p>
              <template v-else-if="treatmentError">
                <p>{{ treatmentError }}</p>
                <BaseButton variant="secondary" class="mt-2" @click="loadTreatments"
                  >Opnieuw proberen</BaseButton
                >
              </template>
              <p v-else-if="treatments.length === 0">
                Er zijn geen behandelingen beschikbaar voor dit specialisme.
              </p>
            </div>
            <div class="grid grid-cols-1 gap-5 sm:grid-cols-2">
              <div class="sm:col-span-2">
                <TextAreaField
                  id="referral-reason"
                  v-model="draft.reasonForReferral"
                  label="Reden van verwijzing en vraagstelling aan de specialist"
                  hint="Beschrijf waarom je verwijst en welke vraag je aan de specialist stelt."
                  :rows="5"
                  :error="fieldError('reasonForReferral')"
                  autocomplete="off"
                  required
                />
              </div>
              <SearchableSelect
                id="referral-urgency"
                v-model="urgencyText"
                label="Urgentie"
                :options="urgencyOptions"
                :error="fieldError('urgency')"
                required
              />
            </div>
          </div>
        </fieldset>

        <fieldset :class="fieldsetClasses">
          <legend class="px-2 text-lg font-semibold">Medische informatie</legend>
          <div v-if="optionsError" class="mb-3 space-y-2" role="status">
            <p>{{ optionsError }}</p>
            <BaseButton variant="secondary" @click="loadOptions">Opnieuw proberen</BaseButton>
          </div>
          <div class="grid grid-cols-1 gap-5 sm:grid-cols-2">
            <div class="sm:col-span-2">
              <TextAreaField
                id="referral-medical-information"
                v-model="draft.medicalInformation"
                label="Relevante medische gegevens"
                hint="Neem alleen gegevens op die voor deze verwijzing relevant zijn."
                :rows="4"
                :error="fieldError('medicalInformation')"
                autocomplete="off"
                required
              />
            </div>
            <SearchableMultiSelect
              id="referral-medication"
              v-model="draft.medication"
              label="Medicatie"
              :options="medicationOptions"
              none-label="Geen medicatie"
              unknown-label="Onbekend"
            />
            <SearchableMultiSelect
              id="referral-allergies"
              v-model="draft.allergies"
              label="Allergieën"
              :options="allergyOptions"
              none-label="Geen bekende allergieën"
            />
          </div>
        </fieldset>

        <fieldset :class="fieldsetClasses">
          <legend class="px-2 text-lg font-semibold">Bijlagen (optioneel)</legend>
          <label for="referral-attachments" class="mb-2 block font-medium"
            >Afbeeldingen of pdf’s toevoegen</label
          >
          <input
            id="referral-attachments"
            type="file"
            multiple
            accept=".pdf,.jpg,.jpeg,.png"
            aria-describedby="attachment-hint attachment-error"
            :aria-invalid="!!attachmentError"
            @change="selectAttachments"
            class="block w-full min-w-0 rounded-lg border border-gray-500 p-3 focus:outline-2 focus:outline-blue-600"
          />
          <p id="attachment-hint" class="mt-2 text-sm">
            PDF, JPG/JPEG of PNG. Maximaal 5 bestanden, 10 MB per bestand en 25 MB samen. Opnieuw
            kiezen vervangt de selectie.
          </p>
          <p id="attachment-error" role="status" class="mt-2 text-sm text-red-800">
            {{ attachmentError }}
          </p>
          <ul class="mt-2 list-disc pl-5">
            <li v-for="(file, index) in attachments" :key="index">{{ file.name }}</li>
          </ul>
        </fieldset>
        <div
          class="flex flex-col gap-4 border-t border-gray-200 pt-5 sm:flex-row sm:items-center sm:justify-end"
        >
          <RouterLink
            :to="{ name: 'Referrals' }"
            class="inline-flex min-h-11 items-center justify-center rounded-xl border border-gray-200 bg-white px-5 py-3 text-sm font-medium hover:bg-gray-100 focus:outline-none focus-visible:ring-2 focus-visible:ring-gray-500 focus-visible:ring-offset-2"
          >
            Annuleren
          </RouterLink>
          <BaseButton type="submit" :disabled="saving || lookingUpPatient || loadingTreatments">{{
            saving ? 'Bezig met opslaan…' : 'Verwijzing opslaan'
          }}</BaseButton>
        </div>
      </fieldset>
    </form>
  </section>
</template>
